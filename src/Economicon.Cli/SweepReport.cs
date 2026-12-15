// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// The <c>report.json</c> a sweep leaves beside its worlds' own: which scenario was swept over which seeds,
/// a row per world (its seed, its folder, whether it held, the hash it ended on, how many of its claims did
/// not hold and what its ticks cost) and the whole sweep's totals and tick times
/// (docs/formats/sweep-report-file.md). A row goes onto the stream as its world finishes, so a sweep of
/// thirty-two worlds holds no more of the report than a sweep of one, as <see cref="RunReport"/> holds no
/// more of a long run than of a short one. The totals come after the rows, because that is when they are
/// known; a reader reads a JSON object by name and not by order.
/// </summary>
internal sealed class SweepReport : IDisposable
{
    /// <summary>
    /// The format this engine writes. A sweep's report is its own format and not a run's: it holds worlds
    /// where a run's holds ticks, so a reader has to know which of the two it has opened.
    /// </summary>
    public const int Format = 1;

    // What the writer may hold before it puts it on the stream, as RunReport holds itself to: the bytes a
    // file stream writes in one go, so the bytes waiting are the bound and the row that reached it.
    private const int BytesBeforeAFlush = 4096;

    private readonly Utf8JsonWriter _writer;
    private bool _worldsAreOpen;
    private bool _isClosed;

    private SweepReport(Stream output) => _writer = new Utf8JsonWriter(output);

    /// <summary>
    /// The most bytes the writer has held at once: the flush bound above and the one row that reached it,
    /// however many worlds the sweep ran.
    /// </summary>
    public long MostBytesBuffered { get; private set; }

    /// <summary>
    /// Opens the report and writes everything known before the first world runs: the format, the engine, the
    /// sweep's folder, the scenario with its modules and settings, and the seeds being swept. The list of
    /// worlds is left open for <see cref="World"/>.
    /// </summary>
    public static SweepReport Opened(
        Stream output, ScenarioFile scenario, RunFolder folder, SeedRange seeds, int workerThreads)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(folder);

        var report = new SweepReport(output);
        report.WriteTheHead(scenario, folder, seeds, workerThreads);
        return report;
    }

    /// <summary>One world's row, written as that world finishes.</summary>
    public void World(SweptWorld world, TickTimes times)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(times);

        _writer.WriteStartObject();
        _writer.WriteNumber("seed", world.Seed);
        _writer.WriteString("folder", world.Folder);
        _writer.WriteString("report", RunFiles.Report);
        _writer.WriteBoolean("pass", world.Pass);
        // A world no tick of which closed has no state to hash: its own report says where it broke.
        _writer.WriteString("finalHash", world.FinalHash);
        _writer.WriteNumber("failedAssertions", world.FailedAssertions);
        _writer.WriteNumber("brokenRules", world.BrokenRules);
        _writer.WriteNumber("checks", world.Checks);
        _writer.WriteNumber("errors", world.Errors);
        // Null where every tick of the world held: there is no failure to look at again.
        _writer.WriteString("bundle", world.Bundle);
        _writer.WriteStartObject("tickTimes");
        _writer.WriteNumber("ticks", times.Count);
        ReportJson.ThreeTimes(_writer, times);
        _writer.WriteEndObject();
        _writer.WriteEndObject();
        FlushWhenTheBufferIsFull();
    }

    /// <summary>
    /// Ends the sweep: nothing more goes into the list of worlds, and the totals and the sweep's own tick
    /// times are written after it.
    /// </summary>
    public void Finish(SweepTotals totals, TickTimes everyTick)
    {
        ArgumentNullException.ThrowIfNull(totals);
        ArgumentNullException.ThrowIfNull(everyTick);

        EndTheWorlds();
        _writer.WriteBoolean("pass", totals.Pass);
        _writer.WriteStartObject("totals");
        _writer.WriteNumber("worlds", totals.Worlds);
        _writer.WriteNumber("passed", totals.Passed);
        _writer.WriteNumber("failed", totals.Failed);
        _writer.WriteNumber("errored", totals.Errored);
        _writer.WriteNumber("bundled", totals.Bundled);
        _writer.WriteEndObject();
        _writer.WriteStartObject("tickTimes");
        _writer.WriteNumber("ticks", everyTick.Count);
        ReportJson.ThreeTimes(_writer, everyTick);
        _writer.WriteEndObject();
    }

    /// <summary>Ends the report and leaves nothing in the writer.</summary>
    public void Close()
    {
        if (_isClosed)
        {
            return;
        }

        EndTheWorlds();
        _writer.WriteEndObject();
        _isClosed = true;
        Flush();
    }

    // A report is a whole JSON document even when the sweep gave up partway: whatever is still open is
    // closed, so an agent can always read what the sweep got to (design section 9, every file parses).
    public void Dispose()
    {
        Close();
        _writer.Dispose();
    }

    private void EndTheWorlds()
    {
        if (!_worldsAreOpen)
        {
            return;
        }

        _writer.WriteEndArray();
        _worldsAreOpen = false;
        FlushWhenTheBufferIsFull();
    }

    private void WriteTheHead(
        ScenarioFile scenario, RunFolder folder, SeedRange seeds, int workerThreads)
    {
        _writer.WriteStartObject();
        _writer.WriteNumber("formatVersion", Format);
        ReportJson.Engine(_writer);

        _writer.WriteStartObject("run");
        _writer.WriteString("id", folder.RunId);
        _writer.WriteString("folder", folder.Path);
        _writer.WriteString("report", RunFiles.Report);
        _writer.WriteEndObject();

        // A sweep's worlds each have a seed of their own, so the scenario block carries none and the range
        // stands beside it.
        ReportJson.Scenario(_writer, scenario, seed: null, workerThreads);
        _writer.WriteStartObject("seeds");
        _writer.WriteNumber("from", seeds.From);
        _writer.WriteNumber("to", seeds.To);
        _writer.WriteEndObject();

        _writer.WriteStartArray("worlds");
        _worldsAreOpen = true;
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
