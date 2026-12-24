// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Reports;
using Microsoft.Extensions.Logging;

namespace Economicon.CrashSmoke;

/// <summary>
/// A program that fails on purpose, on one kind of thread per run, so that a test - and the owner - can see
/// what a real process leaves behind when it crashes. It is the smallest thing that has the engine's kinds of
/// thread and nothing else: no window, no world and no content, so a run starts and ends in a moment.
/// </summary>
public static class Program
{
    /// <summary>What a run prints when it was asked for something it does not do.</summary>
    public const string Usage =
        "crash-smoke <frame|simulation|job-worker|background|handled> --reports <folder>";

    /// <summary>The version of this program, which stands for the version of the game in a report.</summary>
    public static string VersionOfThisProgram =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
        ?? "unknown";

    /// <summary>
    /// Ticks the run advances before it fails, so the report shows a tick the run had really reached and not
    /// the zero it started at.
    /// </summary>
    private const int TicksBeforeTheFailure = 7;

    /// <summary>
    /// What this run's log keeps in memory for its report. Small on purpose: a run of this program writes a
    /// handful of lines, and a ring this size shows that the report takes them from memory, since the log's
    /// own stream here goes nowhere at all.
    /// </summary>
    private const int RecentLogBytes = 8 * 1024;

    private const int RecentLogLines = 64;

    /// <summary>
    /// The save this run says it wrote while it was still well, which its report names as the way back.
    /// Nothing is written there: what is under test is what the report names, not the saving.
    /// </summary>
    public const string GoodSave = "saves/before-the-till-jammed.esav";

    /// <summary>The save this run says it wrote once its world had faulted, which no report may name.</summary>
    public const string SaveOfTheBrokenState = "saves/after-the-till-jammed.esav";

    public static async Task<int> Main(string[] args)
    {
        if (args is not [var where, "--reports", var reports] || string.IsNullOrEmpty(reports))
        {
            await Console.Error.WriteLineAsync(Usage).ConfigureAwait(false);
            return ExitCode.UsageError;
        }

        var ticks = new SimulationTicks();

        // The log writes to nowhere, so whatever the report holds of it came from the ring and not from a
        // file: a game's log writes to its run folder and keeps the same ring beside it.
        var recentLog = new RecentLines(RecentLogBytes, RecentLogLines);
        using var log = new JsonLinesLog(
            Stream.Null, world: 1, LogLevel.Information, linesPerTick: RecentLogLines, recentLog);
        var ticking = log.CreateLogger("crash-smoke.ticks");
        using var guard = CrashGuard.Install(reports, TimeProvider.System, () => ticks.Reached, recentLog);

        // This program is the game of this run, and the only thing it can say about itself truthfully is its
        // own version: a game publishes its content here too, and a report names whatever was published last.
        guard.Facts = new CrashFacts { Game = VersionOfThisProgram };

        // The way back: a save of a world that was still well, then one of a world that has faulted, which
        // the guard refuses. A game calls both from where it really writes a save and finds a fault.
        guard.SaveWritten(GoodSave);
        guard.WorldFaulted();
        guard.SaveWritten(SaveOfTheBrokenState);

        var run = new TickedRun(ticks, log, ticking);
        return where switch
        {
            "frame" => OnTheFrameThread(guard, run),
            "simulation" => OnTheSimulationThread(guard, run),
            "job-worker" => OnAJobWorker(guard, run),
            "background" => await OnABackgroundTask(guard, run).ConfigureAwait(false),
            "handled" => HandledWhereItHappened(),
            _ => await UnknownPlace(where).ConfigureAwait(false),
        };
    }

    // The frame loop, which in a game runs on the program's own thread.
    private static int OnTheFrameThread(CrashGuard guard, TickedRun run)
    {
        guard.OnThread(EngineThread.Frame, () =>
        {
            run.AdvanceToTheFailure();
            throw new InvalidOperationException("The till would not open on the frame thread.");
        });
        return ExitCode.CheckFailed;
    }

    private static int OnTheSimulationThread(CrashGuard guard, TickedRun run)
    {
        var simulation = new Thread(() => guard.OnThread(EngineThread.Simulation, () =>
        {
            run.AdvanceToTheFailure();
            throw new InvalidOperationException("The till would not open on the simulation thread.");
        }))
        {
            Name = "Simulation",
            IsBackground = true,
        };
        simulation.Start();
        simulation.Join();
        return ExitCode.CheckFailed;
    }

    // A chunk that throws on a worker is thrown again on the thread that made the call, so the guard here is
    // the frame thread's and the report still has to name the worker.
    private static int OnAJobWorker(CrashGuard guard, TickedRun run)
    {
        using var jobs = new JobScheduler(threadCount: 2);
        guard.OnThread(EngineThread.Frame, () =>
        {
            run.AdvanceToTheFailure();
            jobs.Run(new ChunksThatFailOnAWorker(), ChunksThatFailOnAWorker.Chunks, chunkSize: 1);
        });
        return ExitCode.CheckFailed;
    }

    private static async Task<int> OnABackgroundTask(CrashGuard guard, TickedRun run)
    {
        run.AdvanceToTheFailure();
        await Task.Run(() => guard.OnThread(EngineThread.Background, () =>
            throw new InvalidOperationException("The till would not open on a background task.")))
            .ConfigureAwait(false);
        return ExitCode.CheckFailed;
    }

    // What the engine does with a failure it knows about: the scheduler's rethrow of a chunk's exception,
    // caught where the call was made. Swallowed on purpose - this is the case that must leave no report.
    private static int HandledWhereItHappened()
    {
        using var jobs = new JobScheduler(threadCount: 2);
        try
        {
            jobs.Run(new ChunksThatFailOnAWorker(), ChunksThatFailOnAWorker.Chunks, chunkSize: 1);
        }
        catch (InvalidOperationException handled)
        {
            Console.Out.WriteLine($"Handled where it happened: {handled.Message}");
        }

        return ExitCode.Ok;
    }

    private static async Task<int> UnknownPlace(string where)
    {
        await Console.Error.WriteLineAsync($"There is no '{where}' to fail on. {Usage}").ConfigureAwait(false);
        return ExitCode.UsageError;
    }

    /// <summary>
    /// The run's tick counter and its log together: a tick advances the counter and leaves a line, so the
    /// report holds the ticks the run really reached before it failed.
    /// </summary>
    private sealed class TickedRun(SimulationTicks ticks, JsonLinesLog log, JsonLinesLogger ticking)
    {
        internal void AdvanceToTheFailure()
        {
            for (var tick = 0; tick < TicksBeforeTheFailure; tick++)
            {
                ticks.Advance();
                log.Tick = ticks.Reached;
                ticking.Write(LogLevel.Information, "Tick {Tick} ran", ticks.Reached);
            }
        }
    }
}
