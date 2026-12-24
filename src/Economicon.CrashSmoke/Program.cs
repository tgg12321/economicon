// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core.Jobs;
using Economicon.Reports;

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

    public static async Task<int> Main(string[] args)
    {
        if (args is not [var where, "--reports", var reports] || string.IsNullOrEmpty(reports))
        {
            await Console.Error.WriteLineAsync(Usage).ConfigureAwait(false);
            return ExitCode.UsageError;
        }

        var ticks = new SimulationTicks();
        using var guard = CrashGuard.Install(reports, TimeProvider.System, () => ticks.Reached);

        // This program is the game of this run, and the only thing it can say about itself truthfully is its
        // own version: a game publishes its content here too, and a report names whatever was published last.
        guard.Facts = new CrashFacts { Game = VersionOfThisProgram };

        return where switch
        {
            "frame" => OnTheFrameThread(guard, ticks),
            "simulation" => OnTheSimulationThread(guard, ticks),
            "job-worker" => OnAJobWorker(guard, ticks),
            "background" => await OnABackgroundTask(guard, ticks).ConfigureAwait(false),
            "handled" => HandledWhereItHappened(),
            _ => await UnknownPlace(where).ConfigureAwait(false),
        };
    }

    // The frame loop, which in a game runs on the program's own thread.
    private static int OnTheFrameThread(CrashGuard guard, SimulationTicks ticks)
    {
        guard.OnThread(EngineThread.Frame, () =>
        {
            AdvanceToTheFailure(ticks);
            throw new InvalidOperationException("The till would not open on the frame thread.");
        });
        return ExitCode.CheckFailed;
    }

    private static int OnTheSimulationThread(CrashGuard guard, SimulationTicks ticks)
    {
        var simulation = new Thread(() => guard.OnThread(EngineThread.Simulation, () =>
        {
            AdvanceToTheFailure(ticks);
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
    private static int OnAJobWorker(CrashGuard guard, SimulationTicks ticks)
    {
        using var jobs = new JobScheduler(threadCount: 2);
        guard.OnThread(EngineThread.Frame, () =>
        {
            AdvanceToTheFailure(ticks);
            jobs.Run(new ChunksThatFailOnAWorker(), ChunksThatFailOnAWorker.Chunks, chunkSize: 1);
        });
        return ExitCode.CheckFailed;
    }

    private static async Task<int> OnABackgroundTask(CrashGuard guard, SimulationTicks ticks)
    {
        AdvanceToTheFailure(ticks);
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

    private static void AdvanceToTheFailure(SimulationTicks ticks)
    {
        for (var tick = 0; tick < TicksBeforeTheFailure; tick++)
        {
            ticks.Advance();
        }
    }
}
