// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// <c>econ bisect</c>: where two recordings of the same scenario first part ways. The checkpoint trails say
/// which checkpoint interval the runs differ inside of, one re-simulation of each walks that far a tick at a
/// time with every store hashed, and the two worlds standing at the first differing tick are diffed, so the
/// answer is a tick, the stores, and the entity or row and field inside them (design section 6). That is
/// what a desync report is made of: two players send their runs, and nothing but the two files is needed.
/// </summary>
internal static class BisectCommand
{
    // A playback keeps the latest tick's zones and metric samples alone, as a scenario run does.
    private const int TheLatestTickAlone = 1;

    // What one chunk of a written world holds before it is compressed, as a run's own snapshots use
    // (ScenarioRun): well inside the largest chunk econ diff reads back.
    private const int SnapshotChunkBytes = 256 * 1024;

    public static int Run(string[] options, VerbHost host)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(host);

        var asked = BisectOptions.Parse(options, out var whyNot);
        if (asked is null)
        {
            host.Error.WriteLine(
                $"{whyNot}{(whyNot is null ? string.Empty : " ")}Usage: {Verbs.Bisect.Usage}. "
                + $"Got: econ bisect {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        // The folder is made before either recording is read, so a path that cannot hold the two worlds is
        // answered as the command line it is and not after two re-simulations.
        if (asked.Snapshots is { } folder && !Made(folder, host))
        {
            return ExitCode.UsageError;
        }

        var first = Read(asked.First, host);
        var second = Read(asked.Second, host);
        if (first is null || second is null)
        {
            return ExitCode.UsageError;
        }

        // Both re-simulations play a recording back, and a recording holds how many defs its run read and
        // never the defs themselves, so the content comes from the command line. One list serves both: two
        // runs that can be compared at all are of the same scenario, and one database serves many worlds.
        // The packs' own code is loaded with them, so both worlds are built from the modules a mod brought.
        var content = NamedPacks.Read(
            asked.Packs, "Cannot compare the two runs", host.Catalog, host.Error, asked.Limit,
            out var playing, out var fingerprint);
        return content is not { } world
            ? ExitCode.ContentFaults
            : Compare(first, second, world, fingerprint, asked, host with { Catalog = playing });
    }

    /// <summary>
    /// The recording of the run at <paramref name="path"/>, which is either a replay file or the run folder
    /// one was recorded into, or null once the reader's own account of why it is no replay has been printed.
    /// </summary>
    private static Replay? Read(string path, VerbHost host)
    {
        var file = Directory.Exists(path) ? Path.Combine(path, RunFiles.Replay) : path;
        try
        {
            using var bytes = File.OpenRead(file);
            return Replay.ReadFrom(bytes, new ReplayReadLimits());
        }
        catch (Exception cannotRead)
            when (cannotRead is IOException or UnauthorizedAccessException or ByteFormatException)
        {
            // Two files are being read and only one failed, so every message names the one it was.
            host.Error.WriteLine($"Cannot read the replay '{file}': {cannotRead.Message}");
            return null;
        }
    }

    private static bool Made(string folder, VerbHost host)
    {
        try
        {
            Directory.CreateDirectory(folder);
            return true;
        }
        catch (Exception cannotMake) when (cannotMake is IOException or UnauthorizedAccessException)
        {
            host.Error.WriteLine($"Cannot write the snapshots into '{folder}': {cannotMake.Message}");
            return false;
        }
    }

    private static int Compare(
        Replay first, Replay second, ScenarioWorldContent content, ContentFingerprint fingerprint,
        BisectOptions asked, VerbHost host)
    {
        // The log outlives the search: it is what remembers the system a world was running, which the
        // engine-error message names.
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        RunDivergence divergence;
        (string First, string Second)? written;
        // What the whole search took: the trail comparison, both re-simulations and the diff at the tick they
        // part ways at. The host reads the clock, never the worlds: a simulation reads no clock (econ replay).
        var started = host.Time.GetTimestamp();
        try
        {
            divergence = Searched(first, second, content, fingerprint, asked, host, log, out written);
        }
        catch (RunsCannotBeComparedException refused)
        {
            // Two runs that cannot be lined up tick for tick, or one that does not play its own recording
            // back: the message names both sides of what differs.
            host.Error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }
        catch (Exception problem)
            when (problem is ReplayRecordedElsewhereException or WorldLoadException or ByteFormatException)
        {
            // A recording this build cannot play back at all, or a world of it that will not load: the two
            // files are not a pair to compare. The packs are the command line's to name, so a search refused
            // over content left unloaded leaves the code econ replay leaves for it, and one refused on the
            // binary's own module list or engine version stays the command line's fault.
            host.Error.WriteLine($"Cannot compare the two runs: {problem.Message}");
            return problem is ReplayRecordedElsewhereException { OverOtherContent: true }
                ? ExitCode.ReplayOverOtherContent
                : ExitCode.UsageError;
        }
        catch (Exception failure)
        {
            // The load boundary a host has around a module's code, as econ replay has around a playback:
            // what a system of the engine or of a mod threw while the two runs were being re-simulated is
            // named with the system the world was running, and never a stack trace a shell has to read.
            host.Error.WriteLine(
                $"Engine error while re-simulating the two runs in system '{log.System}': {failure.Message}");
            return ExitCode.EngineError;
        }
        var milliseconds =
            (long)host.Time.GetElapsedTime(started, host.Time.GetTimestamp()).TotalMilliseconds;
        Answer(divergence, first.WorldInputs.CheckpointInterval, written, milliseconds, asked, host);
        return divergence.Tick is null ? ExitCode.Ok : ExitCode.DifferencesFound;
    }

    /// <summary>
    /// Where the two runs part ways, found from their checkpoint trails and one re-simulation of each, with
    /// <paramref name="written"/> left holding the two worlds at that tick where the command line asked for
    /// them.
    /// </summary>
    private static RunDivergence Searched(
        Replay first,
        Replay second,
        ScenarioWorldContent content,
        ContentFingerprint fingerprint,
        BisectOptions asked,
        VerbHost host,
        JsonLinesLog log,
        out (string First, string Second)? written)
    {
        using var jobs = new JobScheduler(asked.Threads ?? JobThreads.Default);

        // Each world samples its own metrics: a sampler belongs to one world, and two runs are re-simulated.
        using var firstMetrics = new MetricSampler(TheLatestTickAlone);
        using var secondMetrics = new MetricSampler(TheLatestTickAlone);

        // A lambda cannot write to an out parameter, so the callback fills a local the search hands back.
        (string First, string Second)? files = null;
        var divergence = RunDivergence.Between(
            first,
            second,
            host.Catalog.New,
            TheHost(host.Time, log, firstMetrics, jobs, content, fingerprint),
            TheHost(host.Time, log, secondMetrics, jobs, content, fingerprint),
            StatePage.Of(SnapshotBounds.TheLimits, asked.From, asked.Limit),
            asked.Snapshots is { } folder
                ? (tick, firstWorld, secondWorld) =>
                    files = TheWorldsWritten(folder, tick, firstWorld, secondWorld)
                : null);
        written = files;
        return divergence;
    }

    // Everything a playback is given but the recording itself, including the content both runs read. No
    // check interval of its own: a playback checks the rules as a world of these modules checks them by
    // default (econ replay). Both worlds read one database: a database is read-only once loaded, so the two
    // re-simulations share it as many worlds of a game share one (goal.md, T2).
    private static ReplayWorldHost TheHost(
        TimeProvider time, JsonLinesLog log, MetricSampler metrics, JobScheduler jobs,
        ScenarioWorldContent content, ContentFingerprint fingerprint) =>
        new()
        {
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(time, TheLatestTickAlone, jobs.ThreadCount),
            Jobs = jobs,
            Defs = content.Defs,
            Rules = content.Rules,
            Content = fingerprint,
        };

    // Both worlds as they stood at the tick they parted ways at, which is the only moment they exist
    // together: written as snapshots, they are read back by econ diff and by econ inspect like any other.
    private static (string First, string Second) TheWorldsWritten(
        string folder, long tick, World first, World second) =>
        (WrittenInto(folder, "first", tick, first), WrittenInto(folder, "second", tick, second));

    private static string WrittenInto(string folder, string which, long tick, World world)
    {
        var file = Path.Combine(folder, RunFiles.SnapshotOf(which, tick));
        using var to = File.Create(file);
        WorldSnapshot.Of(world).WriteTo(to, SnapshotChunkBytes);
        return file;
    }

    private static void Answer(
        RunDivergence divergence,
        int interval,
        (string First, string Second)? written,
        long milliseconds,
        BisectOptions asked,
        VerbHost host)
    {
        using var report = new MemoryStream();
        BisectReportJson.Write(divergence, interval, written, milliseconds, report);
        if (asked.Json)
        {
            JsonAnswer.Write(
                host.Output, Encoding.UTF8.GetString(report.GetBuffer(), 0, (int)report.Length));
            return;
        }

        Say(divergence, interval, written, host.Output);
    }

    // The same facts the JSON report holds, for a person to read. Two runs that part ways is a result, not
    // an error: it goes to the output, where the tick a tool asked for is.
    private static void Say(
        RunDivergence divergence, int interval, (string First, string Second)? written, TextWriter output)
    {
        var compared = FormattableString.Invariant(
            $"{divergence.CheckpointsCompared} checkpoints every {interval} ticks");
        if (divergence.Tick is not { } tick)
        {
            // Two runs of different lengths share only the checkpoints up to where the shorter trail ran
            // out, and the ticks past the last of those were walked one by one. Saying how far that reached
            // keeps "they do not part ways" from reading as a claim about ticks only one of them ran.
            var reach = divergence.IntervalTo is { } reached
                ? FormattableString.Invariant($" up to tick {reached}, as far as both of them ran")
                : string.Empty;
            output.WriteLine($"The two runs do not part ways{reach}: {compared} hold the same hash.");
            return;
        }

        var searched = FormattableString.Invariant(
            $"the interval from {divergence.IntervalFrom} to {divergence.IntervalTo}");
        var ticks = FormattableString.Invariant(
            $"{divergence.FirstTicks} ticks of the first and {divergence.SecondTicks} of the second");
        var walked = FormattableString.Invariant($"{divergence.ReSimulations} runs: {ticks}");
        output.WriteLine(FormattableString.Invariant(
            $"The two runs first part ways at tick {tick}, inside {searched} that {compared} pointed at."));
        output.WriteLine($"Re-simulated {walked}.");
        output.WriteLine($"Stores that differ there: {string.Join(", ", divergence.Stores)}");
        if (written is { } files)
        {
            output.WriteLine($"Wrote both worlds at that tick to '{files.First}' and '{files.Second}'.");
        }

        AnswerText.Write(TheDifferences(divergence), output);
    }

    private static string TheDifferences(RunDivergence divergence)
    {
        using var page = new MemoryStream();
        DiffReportJson.Write(divergence.Differences, page);
        return Encoding.UTF8.GetString(page.GetBuffer(), 0, (int)page.Length);
    }
}
