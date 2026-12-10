// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The <c>report.json</c> one run leaves: what ran, whether it passed, where the ticks went, what its
/// metrics came to, the hash of its state at each checkpoint, and the errors it met
/// (docs/formats/report-file.md). It is written in the order a run learns it - the head before the first
/// tick, the hash trail tick by tick, the rest when the run ends - and it puts its bytes on the stream as
/// it goes, so neither the report nor the writer grows with the length of the run (progress.md, T2).
/// </summary>
internal sealed class RunReport : IDisposable
{
    /// <summary>
    /// The format this engine writes, carried by the file as the scenario file carries its own, so a reader
    /// can refuse a format it does not know before it trusts a single field.
    /// </summary>
    public const int Format = 1;

    // What the writer may hold before it puts it on the stream: the bytes a file stream writes in one go
    // (its own default buffer), so a flush is one write and the writer never holds more than that and the
    // entry that filled it, however many entries the run has (M0's writers held the whole file).
    private const int BytesBeforeAFlush = 4096;

    // A hash is written as the sixteen hexadecimal digits the hash trail file writes, into a buffer on the
    // stack: a checkpoint of a run whose interval is 1 happens every tick and may not allocate.
    private const int HexDigitsOfAHash = 16;

    private readonly Stream _output;
    private readonly Utf8JsonWriter _writer;
    private bool _trailIsOpen;
    private bool _isClosed;

    private RunReport(Stream output)
    {
        _output = output;
        _writer = new Utf8JsonWriter(output);
    }

    /// <summary>
    /// The most bytes the writer has held at once, which is what shows that it does not keep the report:
    /// the flush bound above and the one entry that reached it, whatever the run wrote.
    /// </summary>
    public long MostBytesBuffered { get; private set; }

    /// <summary>
    /// Opens the report on <paramref name="output"/> and writes everything known before the first tick: the
    /// format, the engine, the run folder and its files, and the scenario with its modules and settings.
    /// The hash trail is left open for <see cref="HashTick"/>.
    /// </summary>
    public static RunReport Opened(
        Stream output, ScenarioFile scenario, RunFolder folder, bool writesTrace, int workerThreads)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(folder);

        var report = new RunReport(output);
        report.WriteTheHead(scenario, folder, writesTrace, workerThreads);
        return report;
    }

    /// <summary>The hash the world's state had when <paramref name="tick"/> closed, as one trail entry.</summary>
    public void HashTick(long tick, ulong hash)
    {
        Span<char> hex = stackalloc char[HexDigitsOfAHash];
        WriteHash(hex, hash);
        _writer.WriteStartObject();
        _writer.WriteNumber("tick", tick);
        _writer.WriteString("hash", hex);
        _writer.WriteEndObject();
        FlushWhenTheBufferIsFull();
    }

    /// <summary>Ends the hash trail: nothing more goes into it, and the sections after it may be written.</summary>
    public void EndTheHashTrail()
    {
        _writer.WriteEndArray();
        _trailIsOpen = false;
        FlushWhenTheBufferIsFull();
    }

    /// <summary>Whether every assertion of the run held and no engine error stopped it.</summary>
    public void Pass(bool passed) => _writer.WriteBoolean("pass", passed);

    /// <summary>
    /// Every claim the scenario made, in the order it made them: what it was about, the tick it was about,
    /// the value it expected, the value the world held there and whether it held. A claim about a tick the
    /// run never reached holds no value at all.
    /// </summary>
    public void Assertions(ScenarioAssertions assertions)
    {
        ArgumentNullException.ThrowIfNull(assertions);

        _writer.WriteStartArray("assertions");
        foreach (var claim in assertions.All)
        {
            _writer.WriteStartObject();
            _writer.WriteString("select", claim.Selector);
            _writer.WriteNumber("tick", claim.Tick);
            WriteTheValue("expected", claim.Kind, claim.Expected);
            if (claim.Judged)
            {
                WriteTheValue("actual", claim.Kind, claim.Actual);
            }
            else
            {
                _writer.WriteNull("actual");
            }

            _writer.WriteBoolean("pass", claim.Held);
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }

    /// <summary>
    /// What a whole tick of the run took, as the median, the 99th percentile and the maximum of the ticks
    /// that ran, with how many of them there were.
    /// </summary>
    public void TickTimes(TickTimes ticks)
    {
        ArgumentNullException.ThrowIfNull(ticks);

        _writer.WriteStartObject("tickTimes");
        _writer.WriteNumber("ticks", ticks.Count);
        WriteTheThreeTimes(ticks);
        _writer.WriteEndObject();
        FlushWhenTheBufferIsFull();
    }

    /// <summary>
    /// Every system the run's world ran, in the order it ran them, each with the module that brought it, the
    /// phase it runs in and its own three times: which module, engine or mod, spent the tick.
    /// </summary>
    public void Systems(World world, TickTimes[] times)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(times);

        _writer.WriteStartArray("systems");
        for (var order = 0; order < world.SystemCount; order++)
        {
            _writer.WriteStartObject();
            _writer.WriteString("system", world.GetSystem(order).ToString());
            _writer.WriteString("module", world.GetModule(order).ToString());
            _writer.WriteString("phase", world.GetPhase(order).ToString());
            WriteTheThreeTimes(times[order]);
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }

    /// <summary>
    /// Every metric series the run's modules registered, in ordinal order of their names, each with the
    /// value of its last sample and the least and greatest value it was sampled at over the whole run.
    /// </summary>
    public void Metrics(MetricSampler sampler, int[] inNameOrder, MetricRange[] ranges)
    {
        ArgumentNullException.ThrowIfNull(sampler);
        ArgumentNullException.ThrowIfNull(inNameOrder);
        ArgumentNullException.ThrowIfNull(ranges);

        _writer.WriteStartArray("metrics");
        foreach (var series in inNameOrder)
        {
            var range = ranges[series];
            _writer.WriteStartObject();
            _writer.WriteString("name", sampler.GetSeriesName(series));
            _writer.WriteNumber("last", range.Last);
            _writer.WriteNumber("least", range.Least);
            _writer.WriteNumber("greatest", range.Greatest);
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }

    /// <summary>The engine errors the run met, each naming its tick, its system and that system's module.</summary>
    public void Errors(IReadOnlyList<RunError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        _writer.WriteStartArray("errors");
        foreach (var error in errors)
        {
            _writer.WriteStartObject();
            _writer.WriteNumber("tick", error.Tick);
            _writer.WriteString("system", error.System);
            _writer.WriteString("module", error.Module);
            _writer.WriteString("message", error.Message);
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }

    /// <summary>
    /// What the run's hitch capture came to, and the hitches it holds in full: a tick over the budget with
    /// its duration and the zones that were open in it. A run that captured none says so with
    /// <c>hitchCapture</c> null and an empty list. The hitches come from the capture's own file, whose
    /// bytes go onto the report's stream as they are read, so a report of ten thousand hitches costs the
    /// writer no more than a report of one (progress.md, T5).
    /// </summary>
    public void Hitches(HitchCapture? capture)
    {
        if (capture is null)
        {
            _writer.WriteNull("hitchCapture");
            _writer.WriteStartArray("hitches");
            _writer.WriteEndArray();
            FlushWhenTheBufferIsFull();
            return;
        }

        _writer.WriteStartObject("hitchCapture");
        _writer.WriteNumber("budgetMicroseconds", capture.BudgetMicroseconds);
        _writer.WriteNumber("limit", capture.Limit);
        _writer.WriteNumber("captured", capture.Captured);
        _writer.WriteNumber("total", capture.Total);
        _writer.WriteEndObject();

        // The brackets are the writer's and what is between them is the capture's: a writer that has put no
        // value into an array adds no comma of its own, so the raw bytes go on the stream behind it.
        _writer.WriteStartArray("hitches");
        Flush();
        capture.CopyTheHitchesOnto(_output);
        _writer.WriteEndArray();
        FlushWhenTheBufferIsFull();
    }

    /// <summary>Ends the report and leaves nothing in the writer.</summary>
    public void Close()
    {
        if (_isClosed)
        {
            return;
        }

        if (_trailIsOpen)
        {
            EndTheHashTrail();
        }

        _writer.WriteEndObject();
        _isClosed = true;
        Flush();
    }

    // A report is a whole JSON document even when whoever was writing it gave up: whatever is still open is
    // closed, so an agent can always read what the run got to (design section 9, every file parses).
    public void Dispose()
    {
        Close();
        _writer.Dispose();
    }

    // Into a buffer on the stack: a checkpoint of a run whose interval is 1 happens every tick and may not
    // allocate.
    private static void WriteHash(Span<char> hex, ulong hash)
    {
        if (!hash.TryFormat(hex, out _, "x16", CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException($"A 64-bit hash does not fit {HexDigitsOfAHash} hex digits.");
        }
    }

    private void WriteTheHead(ScenarioFile scenario, RunFolder folder, bool writesTrace, int workerThreads)
    {
        _writer.WriteStartObject();
        _writer.WriteNumber("formatVersion", Format);

        _writer.WriteStartObject("engine");
        _writer.WriteString("name", EngineInfo.Name);
        _writer.WriteNumber("contractVersion", EngineInfo.ContractVersion);
        _writer.WriteEndObject();

        _writer.WriteStartObject("run");
        _writer.WriteString("id", folder.RunId);
        _writer.WriteString("folder", folder.Path);
        _writer.WriteString("log", RunFiles.Log);
        _writer.WriteString("report", RunFiles.Report);
        if (writesTrace)
        {
            _writer.WriteString("trace", RunFiles.Trace);
        }
        else
        {
            _writer.WriteNull("trace");
        }

        _writer.WriteEndObject();

        WriteTheScenario(scenario, workerThreads);
        _writer.WriteStartArray("hashTrail");
        _trailIsOpen = true;
        Flush();
    }

    private void WriteTheScenario(ScenarioFile scenario, int workerThreads)
    {
        _writer.WriteStartObject("scenario");
        _writer.WriteString("name", scenario.Name.ToString());
        _writer.WriteString("path", scenario.Path);
        _writer.WriteNumber("seed", scenario.Seed.Value);
        _writer.WriteNumber("ticks", scenario.Ticks);
        _writer.WriteStartArray("modules");
        foreach (var module in scenario.Modules)
        {
            _writer.WriteStartObject();
            _writer.WriteString("id", module.Id.ToString());
            _writer.WriteString("version", module.Version.ToString());
            _writer.WriteEndObject();
        }

        _writer.WriteEndArray();
        _writer.WriteStartObject("settings");
        _writer.WriteNumber("checkpointInterval", scenario.Settings.CheckpointInterval);
        _writer.WriteNumber("hitchBudgetMicroseconds", scenario.Settings.HitchBudgetMicroseconds);
        _writer.WriteNumber("hitchLimit", scenario.Settings.HitchLimit);
        _writer.WriteNumber("pageSize", scenario.Settings.PageSize);
        _writer.WriteNumber("maximumEntities", scenario.Settings.MaximumEntities);

        // The count the run really ran on, which is the setting unless the command line said otherwise: the
        // times beside it were measured on these threads, so a reader of the report is told which.
        _writer.WriteNumber("workerThreads", workerThreads);
        _writer.WriteEndObject();
        _writer.WriteEndObject();
    }

    // A value as its own kind writes it: a hash as the digits the trail writes, a count as a whole number,
    // an exact fraction as the decimal it prints as, which is the decimal a scenario file reads back.
    private void WriteTheValue(string field, AssertedKind kind, long raw)
    {
        switch (kind)
        {
            case AssertedKind.Hash:
                Span<char> hex = stackalloc char[HexDigitsOfAHash];
                WriteHash(hex, unchecked((ulong)raw));
                _writer.WriteString(field, hex);
                break;
            case AssertedKind.WholeNumber:
                _writer.WriteNumber(field, raw);
                break;
            default:
                _writer.WritePropertyName(field);
                _writer.WriteRawValue(Fixed64.FromRaw(raw).ToString(), skipInputValidation: true);
                break;
        }
    }

    private void WriteTheThreeTimes(TickTimes times)
    {
        _writer.WriteNumber("medianNanoseconds", times.AtPercent(50));
        _writer.WriteNumber("percentile99Nanoseconds", times.AtPercent(99));
        _writer.WriteNumber("maximumNanoseconds", times.MaximumNanoseconds);
    }

    private void FlushWhenTheBufferIsFull()
    {
        if (_writer.BytesPending >= BytesBeforeAFlush)
        {
            Flush();
            return;
        }

        RememberTheBuffer();
    }

    private void Flush()
    {
        RememberTheBuffer();
        _writer.Flush();
    }

    private void RememberTheBuffer()
    {
        if (_writer.BytesPending > MostBytesBuffered)
        {
            MostBytesBuffered = _writer.BytesPending;
        }
    }
}
