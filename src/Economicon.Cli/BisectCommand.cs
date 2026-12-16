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

        var first = Read(asked.First, host);
        var second = Read(asked.Second, host);
        return first is null || second is null
            ? ExitCode.UsageError
            : Compare(first, second, asked, host);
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

    private static int Compare(Replay first, Replay second, BisectOptions asked, VerbHost host)
    {
        using var jobs = new JobScheduler(asked.Threads ?? JobThreads.Default);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);

        // Each world samples its own metrics: a sampler belongs to one world, and two runs are re-simulated.
        using var firstMetrics = new MetricSampler(TheLatestTickAlone);
        using var secondMetrics = new MetricSampler(TheLatestTickAlone);
        RunDivergence divergence;
        try
        {
            divergence = RunDivergence.Between(
                first,
                second,
                host.Catalog.New,
                TheHost(host.Time, log, firstMetrics, jobs),
                TheHost(host.Time, log, secondMetrics, jobs),
                StatePage.Of(SnapshotBounds.TheLimits, asked.From, asked.Limit));
        }
        catch (ReplayRecordedElsewhereException refused)
        {
            host.Error.WriteLine($"Cannot compare the two runs: {refused.Message}");
            return ExitCode.UsageError;
        }
        catch (RunsCannotBeComparedException refused)
        {
            // Two runs that cannot be lined up tick for tick, or one that does not play its own recording
            // back: the message names both sides of what differs.
            host.Error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }
        catch (Exception problem) when (problem is WorldLoadException or ByteFormatException)
        {
            host.Error.WriteLine($"Cannot compare the two runs: {problem.Message}");
            return ExitCode.UsageError;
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

        Answer(divergence, first.WorldInputs.CheckpointInterval, asked, host);
        return divergence.Tick is null ? ExitCode.Ok : ExitCode.DifferencesFound;
    }

    // Everything a playback is given but the recording itself. No check interval of its own: a playback
    // checks the rules as a world of these modules checks them by default (econ replay).
    private static ReplayWorldHost TheHost(
        TimeProvider time, JsonLinesLog log, MetricSampler metrics, JobScheduler jobs) =>
        new()
        {
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(time, TheLatestTickAlone, jobs.ThreadCount),
            Jobs = jobs,
        };

    private static void Answer(RunDivergence divergence, int interval, BisectOptions asked, VerbHost host)
    {
        using var report = new MemoryStream();
        BisectReportJson.Write(divergence, interval, report);
        if (asked.Json)
        {
            JsonAnswer.Write(
                host.Output, Encoding.UTF8.GetString(report.GetBuffer(), 0, (int)report.Length));
            return;
        }

        Say(divergence, interval, host.Output);
    }

    // The same facts the JSON report holds, for a person to read. Two runs that part ways is a result, not
    // an error: it goes to the output, where the tick a tool asked for is.
    private static void Say(RunDivergence divergence, int interval, TextWriter output)
    {
        var compared = FormattableString.Invariant(
            $"{divergence.CheckpointsCompared} checkpoints every {interval} ticks");
        if (divergence.Tick is not { } tick)
        {
            output.WriteLine($"The two runs do not part ways: {compared} hold the same hash.");
            return;
        }

        var searched = FormattableString.Invariant(
            $"the interval from {divergence.IntervalFrom} to {divergence.IntervalTo}");
        var walked = FormattableString.Invariant(
            $"{divergence.FirstTicks} ticks of the first and {divergence.SecondTicks} of the second");
        output.WriteLine(FormattableString.Invariant(
            $"The two runs first part ways at tick {tick}, inside {searched} that {compared} pointed at."));
        output.WriteLine($"Re-simulated {walked}.");
        output.WriteLine($"Stores that differ there: {string.Join(", ", divergence.Stores)}");
        AnswerText.Write(TheDifferences(divergence), output);
    }

    private static string TheDifferences(RunDivergence divergence)
    {
        using var page = new MemoryStream();
        DiffReportJson.Write(divergence.Differences, page);
        return Encoding.UTF8.GetString(page.GetBuffer(), 0, (int)page.Length);
    }
}
