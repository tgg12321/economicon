// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The <c>report.json</c> one run leaves: what ran, whether it passed, where the ticks went, what its
/// metrics came to, the hash of its state at each checkpoint, and the errors it met
/// (docs/formats/report-file.md). It is written in the order a run learns it - the head before the first
/// tick, the hash trail tick by tick, the rest when the run ends - and it puts its bytes on the stream as
/// it goes, so neither the report nor the writer grows with the length of the run (progress.md, T2).
/// </summary>
internal sealed partial class RunReport : IDisposable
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
        Stream output, ScenarioFile scenario, RunFolder folder, bool writesTrace, bool keepsSnapshot,
        int workerThreads, long codeLoadNanoseconds = 0)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(folder);

        var report = new RunReport(output);
        report.WriteTheHead(scenario, folder, writesTrace, keepsSnapshot, workerThreads, codeLoadNanoseconds);
        return report;
    }

    /// <summary>The hash the world's state had when <paramref name="tick"/> closed, as one trail entry.</summary>
    public void HashTick(long tick, ulong hash)
    {
        _writer.WriteStartObject();
        _writer.WriteNumber("tick", tick);
        ReportJson.Hash(_writer, "hash", hash);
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
    /// What the run's orders came to: the counts over the whole run and slot by slot, and the orders its
    /// world refused, up to the limit the run passed in and with how many there were in all. A run nobody
    /// gave an order to says so with zeros and an empty list.
    /// </summary>
    public void Commands(CommandTally tally)
    {
        ArgumentNullException.ThrowIfNull(tally);

        _writer.WriteStartObject("commands");
        _writer.WriteNumber("submitted", tally.Submitted);
        _writer.WriteNumber("applied", tally.Applied);
        _writer.WriteNumber("rejected", tally.Rejected);
        _writer.WriteNumber("rejectedLimit", tally.RejectedLimit);
        _writer.WriteNumber("rejectedListed", tally.Listed.Length);
        _writer.WriteStartArray("slots");
        for (var slot = 0; slot < tally.SlotCount; slot++)
        {
            var counts = tally.Of(slot);
            _writer.WriteStartObject();
            _writer.WriteNumber("slot", counts.Slot);
            _writer.WriteNumber("submitted", counts.Submitted);
            _writer.WriteNumber("applied", counts.Applied);
            _writer.WriteNumber("rejected", counts.Rejected);
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
        _writer.WriteEndObject();

        _writer.WriteStartArray("rejectedCommands");
        foreach (var refused in tally.Listed)
        {
            _writer.WriteStartObject();
            _writer.WriteNumber("tick", refused.Tick);
            _writer.WriteNumber("slot", refused.PlayerSlot);
            _writer.WriteNumber("sequence", refused.Sequence);
            _writer.WriteString("type", refused.Type.ToString());
            _writer.WriteString("reason", refused.Reason.ToString());
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
        FlushWhenTheBufferIsFull();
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
        ReportJson.ThreeTimes(_writer, ticks);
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
            ReportJson.ThreeTimes(_writer, times[order]);
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }

    /// <summary>
    /// Every metric series the run's modules registered, in ordinal order of their names, each with the
    /// value of its last sample and the least and greatest value it was sampled at over the whole run.
    /// </summary>
    public void Metrics(RunMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);

        _writer.WriteStartArray("metrics");
        foreach (var (name, range) in metrics.InReportOrder())
        {
            _writer.WriteStartObject();
            _writer.WriteString("name", name);
            _writer.WriteNumber("last", range.Last);
            _writer.WriteNumber("least", range.Least);
            _writer.WriteNumber("greatest", range.Greatest);
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }

    /// <summary>
    /// The stores of the run's world that hold decimal numbers, by <c>pack:name</c>, in the order the world
    /// holds them: a run of any of them holds on the machine and build that ran it alone (design section 5),
    /// which a reader of the report has to know before comparing it with another machine's. Empty for a
    /// world of whole numbers, and written for every run, so no reader has to tell a world of whole numbers
    /// from a report that predates the field.
    /// </summary>
    public void StoresOfDecimalNumbers(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        _writer.WriteStartArray("storesOfDecimalNumbers");
        foreach (var store in world.StoresOfDecimalNumbers)
        {
            _writer.WriteStringValue(store.ToString());
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }

    /// <summary>
    /// The content reloads the run applied: how many, and the last one with the tick it was applied at, the
    /// staging the host named in it, and the fingerprint of the content in use from that tick on. A run
    /// whose content never changed says so with none applied and no last, and every run writes the section,
    /// so no reader has to tell a run with no reload from a report that predates the field.
    /// </summary>
    public void Reloads(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        _writer.WriteStartObject("reloads");
        _writer.WriteNumber("applied", world.Reloads);
        if (world.LastReload is { } last)
        {
            _writer.WriteStartObject("last");
            _writer.WriteNumber("tick", last.Tick);
            _writer.WriteNumber("number", last.Number);
            ReportJson.Hash(_writer, "fingerprint", last.Fingerprint);
            _writer.WriteEndObject();
        }
        else
        {
            _writer.WriteNull("last");
        }

        _writer.WriteEndObject();
        FlushWhenTheBufferIsFull();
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

    private void WriteTheHead(
        ScenarioFile scenario, RunFolder folder, bool writesTrace, bool keepsSnapshot, int workerThreads,
        long codeLoadNanoseconds)
    {
        _writer.WriteStartObject();
        _writer.WriteNumber("formatVersion", Format);
        ReportJson.Engine(_writer);

        _writer.WriteStartObject("run");
        _writer.WriteString("id", folder.RunId);
        _writer.WriteString("folder", folder.Path);
        _writer.WriteString("log", RunFiles.Log);
        _writer.WriteString("report", RunFiles.Report);

        // Always written: every world of a run is played inside a session, and a run nobody gave an order to
        // leaves the log's header alone (work/m2-play-sessions/goal.md, The command log).
        _writer.WriteString("commands", RunFiles.Commands);

        // Always written too, and written as the run goes, so a run that failed names the replay of
        // everything it played up to the failure (work/m2-replays/goal.md).
        _writer.WriteString("replay", RunFiles.Replay);
        if (writesTrace)
        {
            _writer.WriteString("trace", RunFiles.Trace);
        }
        else
        {
            _writer.WriteNull("trace");
        }

        if (keepsSnapshot)
        {
            _writer.WriteString("snapshot", RunFiles.Snapshot);
        }
        else
        {
            _writer.WriteNull("snapshot");
        }

        // What reading the code of this run's packs cost, zero where its scenario named none. Reported and
        // not judged: it is load time, once, before the first tick (work/m6-mod-loader/goal.md, Performance).
        _writer.WriteNumber("codeLoadNanoseconds", codeLoadNanoseconds);
        _writer.WriteEndObject();

        ReportJson.Scenario(_writer, scenario, scenario.Seed, workerThreads);
        _writer.WriteStartArray("hashTrail");
        _trailIsOpen = true;
        Flush();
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
