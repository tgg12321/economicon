// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.InteropServices;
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
        "crash-smoke <frame|simulation|job-worker|background|handled|out-of-memory|second-error|stuck-tick"
        + "|wait-to-be-killed|publish-when-told> --reports <folder> --save <file>";

    /// <summary>
    /// The run asked to be killed: it writes a real log file, so that the report the next start makes of it
    /// holds the log of a run that was killed, and then waits for a kill that no code of its own can catch.
    /// </summary>
    public const string WaitToBeKilled = "wait-to-be-killed";

    /// <summary>
    /// The run that waits to be told to publish another way back, publishes it, and then waits to be killed
    /// without publishing anything after it. A test holds the run's marker open across that publish, so the
    /// way back is in the marker, and in the report the next start writes, only if a write something refused
    /// is kept and tried again.
    /// </summary>
    public const string PublishWhenTold = "publish-when-told";

    /// <summary>What a test makes, beside the save, to tell such a run to publish its other way back.</summary>
    public const string TellItToPublish = ".publish-now";

    /// <summary>What such a run adds to the save's path to name the way back it publishes when it is told.</summary>
    public const string PublishedWhenTold = ".told";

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
    /// What this run writes in the save it names as the way back. A real file, so that a test can see that
    /// writing a report never opens the save it names (goal.md).
    /// </summary>
    public const string SaveContents = "the world as it was before the till jammed";

    /// <summary>
    /// What this run adds to the save's path to name the save it says it wrote once its world had faulted.
    /// No file is written there and no report may name it: it is the state that broke.
    /// </summary>
    public const string BrokenStateSuffix = ".after-the-till-jammed";

    /// <summary>
    /// What a run raises on a second thread while its first report is being written. The first error is the
    /// one worth having, so this one must leave no report and no mark on how the run ends.
    /// </summary>
    public const string TheSecondError = "The second till would not open either.";

    /// <summary>
    /// A wait nothing ever ends, which the run asked for a stuck step answers the report's question about
    /// its tick with. Never set: the process ends under it, which is what the test is about.
    /// </summary>
    private static readonly ManualResetEventSlim AWaitThatNeverEnds = new(initialState: false);

    /// <summary>Held until the second failure is on its way, so that it is really raised while the first
    /// report is being written.</summary>
    private static readonly ManualResetEventSlim ASecondErrorIsOnItsWay = new(initialState: false);

    /// <summary>
    /// How long the run that publishes when it is told waits to be told. Long enough for a test that has a
    /// hold to put on the marker first, and short enough that a run nothing ever tells ends by itself.
    /// </summary>
    private static readonly TimeSpan UntilItIsToldToPublish = TimeSpan.FromSeconds(30);

    public static async Task<int> Main(string[] args)
    {
        if (args is not [var where, "--reports", var reports, "--save", var save]
            || string.IsNullOrEmpty(reports)
            || string.IsNullOrEmpty(save))
        {
            await Console.Error.WriteLineAsync(Usage).ConfigureAwait(false);
            return ExitCode.UsageError;
        }

        var ticks = new SimulationTicks();

        // The log writes to nowhere, so whatever the report holds of it came from the ring and not from a
        // file: a game's log writes to its run folder and keeps the same ring beside it. The run that waits
        // to be killed is the exception - nothing it kept in memory outlives a kill - so that one writes a
        // real file, as a game does, and tells the guard where it is.
        var logFile = TheLogFileOf(where, save);
        var recentLog = new RecentLines(RecentLogBytes, RecentLogLines);
        await using var logStream = logFile is null
            ? Stream.Null

            // No buffer of the stream's own (a size of one): the log hands its lines to the stream and never
            // flushes it, so a buffer here would hold the lines of a run that is killed, which are exactly
            // the lines its report is made of.
            : new FileStream(logFile, FileMode.Create, FileAccess.Write, FileShare.ReadWrite, bufferSize: 1);
        using var log = new JsonLinesLog(
            logStream, world: 1, LogLevel.Information, linesPerTick: RecentLogLines, recentLog);
        var ticking = log.CreateLogger("crash-smoke.ticks");
        using var guard = CrashGuard.Install(reports, TimeProvider.System, TickAnsweredBy(where, ticks), recentLog);
        await WhatAStartSays.AboutTheRunsBeforeThisOneAsync(guard).ConfigureAwait(false);
        await PublishWhatThisRunIsAsync(guard, where, save, logFile).ConfigureAwait(false);
        var run = new TickedRun(ticks, log, ticking);
        return where switch
        {
            "frame" => OnTheFrameThread(guard, run),
            "simulation" => OnTheSimulationThread(guard, run),
            "job-worker" => OnAJobWorker(guard, run),
            "background" => await OnABackgroundTask(guard, run).ConfigureAwait(false),
            "handled" => HandledWhereItHappened(),
            "out-of-memory" => WithNoMemoryLeft(guard, run),
            "second-error" => WithASecondErrorWhileTheReportIsWritten(guard, run, save),
            "stuck-tick" => OnTheFrameThread(guard, run),
            WaitToBeKilled => WaitingToBeKilled(run, log),
            PublishWhenTold => PublishingAWayBackWhenItIsTold(guard, save, run, log),
            _ => await UnknownPlace(where).ConfigureAwait(false),
        };
    }

    // Everything this run tells the guard about itself, as a game does while it loads and plays. The log file
    // comes last on purpose: a marker holds everything published before it was written, so a test that waits
    // for a marker naming this log knows that everything above is in it too.
    private static async Task PublishWhatThisRunIsAsync(
        CrashGuard guard, string where, string save, string? logFile)
    {
        // This program is the game of this run, and the only thing it can say about itself truthfully is its
        // own version: a game publishes its content here too, and a report names whatever was published last.
        guard.Facts = new CrashFacts { Game = VersionOfThisProgram };
        await SaveTheWayBackAndThenTheBrokenStateAsync(guard, where, save).ConfigureAwait(false);
        guard.LogFile = logFile;
    }

    /// <summary>
    /// The way back: a save of a world that was still well, then one of a world that has faulted, which the
    /// guard refuses. A game calls both from where it really writes a save and finds a fault. The first is a
    /// real file, so a test can see that the report named it and never opened it.
    /// </summary>
    private static async Task SaveTheWayBackAndThenTheBrokenStateAsync(
        CrashGuard guard, string where, string save)
    {
        await File.WriteAllTextAsync(save, SaveContents).ConfigureAwait(false);
        guard.SaveWritten(save);
        if (where is PublishWhenTold)
        {
            // This run has another way back to publish when it is told to, and a world that has faulted
            // would refuse it (see PublishingAWayBackWhenItIsTold).
            return;
        }

        guard.WorldFaulted();
        guard.SaveWritten(save + BrokenStateSuffix);
    }

    // The log file of the run that waits to be killed, beside its save so that each of two runs started
    // together writes its own. Every other run keeps its log in memory alone.
    private static string? TheLogFileOf(string where, string save) =>
        where is WaitToBeKilled or PublishWhenTold ? save + ".jsonl" : null;

    /// <summary>
    /// Waits to be told, publishes another way back, and then waits for a kill, publishing nothing after it.
    /// Whatever told it has the run's marker held open meanwhile, so this way back cannot be moved into the
    /// file until the hold goes: what the next start reports of this run is what came to be on disk.
    /// </summary>
    private static int PublishingAWayBackWhenItIsTold(
        CrashGuard guard, string save, TickedRun run, JsonLinesLog log)
    {
        var told = save + PublishedWhenTold;
        File.WriteAllText(told, SaveContents);

        // The ticks and their log lines go in before the wait: whatever tells this run to publish waits
        // first for the marker of a run that is ready to be killed, which names a log with lines in it.
        run.AdvanceToTheFailure();
        log.Flush();
        if (!SpinWait.SpinUntil(() => File.Exists(save + TellItToPublish), UntilItIsToldToPublish))
        {
            Console.Error.WriteLine("Nothing told this run to publish another way back.");
            return ExitCode.CheckFailed;
        }

        guard.SaveWritten(told);
        AWaitThatNeverEnds.Wait();
        return ExitCode.CheckFailed;
    }

    /// <summary>
    /// Runs some ticks, puts them in the log file where a kill cannot take them with it, and then waits for a
    /// kill. Nothing of this run's own code runs again: what the next start reports of it is what is on disk.
    /// </summary>
    private static int WaitingToBeKilled(TickedRun run, JsonLinesLog log)
    {
        run.AdvanceToTheFailure();
        log.Flush();
        AWaitThatNeverEnds.Wait();
        return ExitCode.CheckFailed;
    }

    // What the report asks for as it renders the manifest. A run asked for a stuck step never answers: the
    // manifest is the step that keeps what is left of the limit, so this is what holds a report past the
    // whole of it and leaves the guard to give up and end the process all the same.
    private static Func<long> TickAnsweredBy(string where, SimulationTicks ticks) =>
        string.Equals(where, "stuck-tick", StringComparison.Ordinal)
            ? NoTickThisRunWillEverAnswer
            : () => ticks.Reached;

    private static long NoTickThisRunWillEverAnswer()
    {
        AWaitThatNeverEnds.Wait();
        return 0;
    }

    private static int WithNoMemoryLeft(CrashGuard guard, TickedRun run)
    {
        guard.OnThread(EngineThread.Frame, () =>
        {
            run.AdvanceToTheFailure();

            // A real out-of-memory error from the runtime: more memory than any machine's address space
            // holds, which is refused at once and costs nothing to ask for. An error of this program's own
            // making would not do - the runtime reserves the kind, and the path a report takes under one is
            // exactly what is under test.
            Marshal.AllocHGlobal(nint.MaxValue);
        });
        return ExitCode.CheckFailed;
    }

    // A second failure raised on another thread while the first report is being written, from the one piece
    // of the run's own code a report runs: the flush of its commands.
    private static int WithASecondErrorWhileTheReportIsWritten(CrashGuard guard, TickedRun run, string save)
    {
        var commands = save + ".ecmd";
        File.WriteAllText(commands, "the commands this run recorded");
        guard.CommandLog = new CommandLogBeingWritten(commands, RaiseASecondError);
        return OnTheFrameThread(guard, run);
    }

    private static void RaiseASecondError()
    {
        var second = new Thread(ThrowOnAThreadNobodyWrapped)
        {
            Name = "A second failure",
            IsBackground = true,
        };
        second.Start();

        // The flush returns only once the second failure is on its way, so that the report really is being
        // written when it is raised.
        ASecondErrorIsOnItsWay.Wait();
    }

    private static void ThrowOnAThreadNobodyWrapped()
    {
        ASecondErrorIsOnItsWay.Set();
        throw new InvalidOperationException(TheSecondError);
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
