// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Reports;

/// <summary>
/// Turns an unhandled error into a crash report and ends the process with it. A program installs one at
/// start-up and runs each thread the engine starts through <see cref="OnThread"/>; what escapes a thread
/// nobody wrapped is caught by the process-wide handler, so no failure leaves the process with nothing
/// behind.
/// </summary>
/// <remarks>
/// <para>
/// The report is written where the error was caught and the process ends there, rather than letting the
/// error out: an error that reaches the runtime ends the process through the operating system's own error
/// reporting, which on Windows is a window nobody is there to close and an exit code of the runtime's
/// choosing. Only the first failure is reported; a failure raised while that report is being written is
/// dropped, because the report of the error that started it is the one worth having.
/// </para>
/// <para>
/// Nothing here runs per frame or per tick: a guard costs two event handlers for the life of the process.
/// </para>
/// </remarks>
public sealed class CrashGuard : IDisposable
{
    /// <summary>What a crashed process leaves for the shell: an engine error (design section 9).</summary>
    public const int ExitCode = 3;

    private readonly CrashReport _report;
    private readonly ReportTimeLimit _limit;
    private readonly RunMarkerFile _marker;
    private readonly UnhandledExceptionEventHandler _onUnhandled;

    // Never set. A second failure waits on it while the first is being reported, because the process is
    // about to end and a thread that returns from the runtime's handler lets the runtime end it instead.
    private readonly ManualResetEventSlim _processEnding = new(initialState: false);
    private CrashFacts _facts = new();
    private ImmutableArray<ModInTheRun> _mods = [];
    private MachineFacts _machine = new();
    private string? _lastGoodSave;
    private string? _logFile;
    private CommandLogBeingWritten? _commandLog;
    private int _worldFaulted;
    private int _reported;

    private CrashGuard(CrashReport report, ReportTimeLimit limit, RunMarkerFile marker)
    {
        _report = report;
        _limit = limit;
        _marker = marker;
        _onUnhandled = OnUnhandled;
    }

    /// <summary>
    /// What the run has loaded, which its report names. A run hands over a new one whenever that changes -
    /// when its content is loaded, when a mod is added - and the guard holds it as text until a crash needs
    /// it, because a dying process cannot be asked. A run with nothing loaded leaves it as it is.
    /// </summary>
    public CrashFacts Facts
    {
        // One reference, written and read: a crash on any thread sees whatever the run published last.
        get => Volatile.Read(ref _facts);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Volatile.Write(ref _facts, value);
            PublishTheMarker();
        }
    }

    /// <summary>
    /// The mods whose code the run is running, as a report needs them: which mod an error came from is read
    /// off its stack against these, and each of them may add lines of its own. A run hands over a new list
    /// when it has made its modules; a run with no mods leaves it as it is.
    /// </summary>
    public ImmutableArray<ModInTheRun> ModsInTheRun
    {
        // One array reference, written and read, as Facts is: a crash on any thread sees whatever the run
        // published last. The exchange is what publishes the array itself, which nothing changes afterwards.
        get => _mods;
        set => ImmutableInterlocked.InterlockedExchange(ref _mods, value);
    }

    /// <summary>
    /// The machine the run is on, which its report names. Read once when the guard is installed, while the
    /// process is still well; a host hands over a new one when it has made its graphics device, so that the
    /// report names the device and driver too.
    /// </summary>
    public MachineFacts Machine
    {
        // One reference, written and read, as Facts is: a crash on any thread sees whatever was published
        // last, and nothing here is gathered after the error.
        get => Volatile.Read(ref _machine);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Volatile.Write(ref _machine, value);
            PublishTheMarker();
        }
    }

    /// <summary>
    /// The file the run writes its log to, whose end the report of a run that did not end holds: nothing a
    /// run kept in memory outlives being killed. A run hands it over when it opens its log; one that keeps no
    /// log file leaves it as none and such a report holds no log.
    /// </summary>
    public string? LogFile
    {
        // One reference, written and read, as Facts is: a run opens its log around the time it installs the
        // guard, and only the marker ever reads this.
        get => Volatile.Read(ref _logFile);
        set
        {
            Volatile.Write(ref _logFile, value);
            PublishTheMarker();
        }
    }

    /// <summary>
    /// The runs this start found had not ended properly, with the report written for each from what the run
    /// had left on disk. A game reads these as it starts and can offer the player the way back.
    /// </summary>
    public ImmutableArray<RunThatDidNotEnd> RunsThatDidNotEnd { get; private init; } = [];

    /// <summary>
    /// What this start made of the reports that were already in the folder: how many it kept, how many of
    /// the oldest it removed, and how many things in the folder were not this engine's to touch.
    /// </summary>
    public ReportsInTheFolder Reports { get; private init; } = new(Kept: 0, Removed: 0, NotTheEngines: 0);

    /// <summary>
    /// The markers this start left alone and why: one of another machine, of a shape this build cannot read,
    /// or of a run this process may not ask about. A line each, so that a marker seen and not acted on can be
    /// told from one that was missed.
    /// </summary>
    public ImmutableArray<string> MarkersIgnored { get; private init; } = [];

    /// <summary>
    /// The command log the run is recording, which its report copies so that the crash can be played again.
    /// A run that records hands it over when it starts recording; a run that does not leaves it as none.
    /// </summary>
    public CommandLogBeingWritten? CommandLog
    {
        // One reference, written and read, as Facts is: recording starts long after the guard is installed.
        get => Volatile.Read(ref _commandLog);
        set => Volatile.Write(ref _commandLog, value);
    }

    /// <summary>
    /// The save a crash report sends the player back to: the last one <see cref="SaveWritten"/> was told
    /// about while the world was still well, or none where the run had saved nothing it could go back to.
    /// </summary>
    public string? LastGoodSave => Volatile.Read(ref _lastGoodSave);

    /// <summary>
    /// Installs the process-wide handler and answers the guard that holds it.
    /// <paramref name="reportsFolder"/> is where each crash gets a folder of its own, made when one is
    /// needed. <paramref name="tickReached"/> is asked, as the report is written, for the tick the
    /// simulation had reached; a program with no simulation yet answers zero. <paramref name="recentLog"/>
    /// is the ring the run's log keeps its most recent lines in, which the report puts beside the manifest;
    /// a run whose log keeps none leaves it out and its report holds no log.
    /// </summary>
    public static CrashGuard Install(
        string reportsFolder, TimeProvider time, Func<long> tickReached, RecentLines? recentLog = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(reportsFolder);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(tickReached);

        var limit = ReportTimeLimit.Default;
        var report = new CrashReport(reportsFolder, time, tickReached, recentLog, limit);

        // Before the markers are read and before this run's own report folder could exist, so that nothing
        // this start writes is ever what gets removed.
        var reports = ReportsInTheFolder.TheMostRecentIn(reportsFolder);

        // Before this run's own marker is written, so that nothing here can read it: every marker left in
        // the folder now belonged to a run that started before this one.
        var left = MarkersLeftBehind.NoticedIn(
            reportsFolder, RunMarker.FingerprintOfThisMachine(), report.WriteForARunThatDidNotEnd);
        var guard = new CrashGuard(report, limit, new RunMarkerFile(reportsFolder))
        {
            // Read here and not after the error: it asks the operating system questions and, on macOS,
            // starts a program of its own, neither of which a dying process can be relied on to manage.
            Machine = MachineFacts.OfThisMachine(),
            RunsThatDidNotEnd = left.Reported,
            MarkersIgnored = left.Ignored,
            Reports = reports,
        };
        AppDomain.CurrentDomain.UnhandledException += guard._onUnhandled;

        // The marker of this run, written on this thread rather than left to the marker's own: a run killed a
        // moment after it started has to have left one, and nothing has drawn a frame yet.
        guard._marker.Write(guard.RunAsItCrashed(), logFile: null);
        return guard;
    }

    /// <summary>
    /// Keeps <paramref name="secret"/> out of every report this run writes: a run hands over the token its
    /// control listener is guarded with, and anything else it holds that a report must not carry. The
    /// folders and names of the machine itself are kept out without being handed over (goal.md, "Private by
    /// default").
    /// </summary>
    public void KeepOutOfReports(string secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        _report.KeepOut(secret);
    }

    /// <summary>
    /// Tells the guard the run wrote a save at <paramref name="path"/>. It becomes the way back a report
    /// names, unless the world has already faulted: a save of a state that has broken would send the player
    /// straight back into it, so it is refused here and the last good one stays (goal.md).
    /// </summary>
    public void SaveWritten(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        if (Volatile.Read(ref _worldFaulted) == 0)
        {
            Volatile.Write(ref _lastGoodSave, path);
            PublishTheMarker();
        }
    }

    /// <summary>
    /// Tells the guard the run's world has faulted, so that nothing saved from here on is recorded as a way
    /// back. The host calls it where it finds the fault, which is before the error reaches a thread's top:
    /// a world keeps running long enough to save in between, and that save is of the broken state.
    /// </summary>
    public void WorldFaulted() => Volatile.Write(ref _worldFaulted, 1);

    /// <summary>
    /// Runs <paramref name="body"/> as the whole of a thread of that kind: an error that escapes it leaves a
    /// report naming the kind and ends the process. The frame loop, the simulation thread and work the
    /// engine puts on a task each run through this.
    /// </summary>
    public void OnThread(EngineThread kind, Action body)
    {
        ArgumentNullException.ThrowIfNull(body);
        try
        {
            body();
        }
        catch (Exception error)
        {
            // The top of an engine thread: there is no caller above this to hand the error to, and letting
            // it out would end the process through the runtime with no report (see the remarks).
            Crashed(error, ThreadAReportNames(error, caughtOn: NameOf(kind)));
        }
    }

    /// <summary>
    /// Takes the process-wide handler off again, gives up what the report held ready, and removes this run's
    /// marker: a run that gets this far ended properly and has nothing for a later start to notice.
    /// </summary>
    public void Dispose()
    {
        AppDomain.CurrentDomain.UnhandledException -= _onUnhandled;
        _marker.Dispose();
        _report.Dispose();
        _processEnding.Dispose();
    }

    // What a report of this run would hold, handed to the marker so that a run no code can catch the end of
    // still leaves one. Off the frame thread: a game publishes a save from wherever it writes one.
    private void PublishTheMarker() => _marker.Publish(RunAsItCrashed(), LogFile);

    internal static string NameOf(EngineThread kind) => kind switch
    {
        EngineThread.Frame => "frame",
        EngineThread.Simulation => "simulation",
        EngineThread.JobWorker => "job worker",
        EngineThread.Background => "background task",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The engine starts no such thread."),
    };

    // The thread a report of this failure names, which is not always the one it was caught on. A chunk that
    // threw on a worker has its failure thrown again on the thread that made the parallel call, and a thread
    // that keeps its failure for another to find marks it with its own kind (ThreadAFailureCameFrom). A
    // chunk's worker wins, being the nearest of the three to the failure; the thread that caught it is the
    // answer only where nothing nearer is known.
    internal static string ThreadAReportNames(Exception error, string caughtOn) =>
        JobScheduler.ThreadOfTheFailingChunk(error) > 0 ? NameOf(EngineThread.JobWorker)
        : ThreadAFailureCameFrom.Of(error) is { } kind ? NameOf(kind)
        : caughtOn;

    // The backstop: the runtime raises this for an error that escaped a thread nobody wrapped - a mod's own
    // thread, a library's - and then ends the process itself, so the report has to be written here. It never
    // reaches a stack overflow or an access violation, which the runtime does not raise it for
    // (https://learn.microsoft.com/en-us/dotnet/api/system.appdomain.unhandledexception).
    private void OnUnhandled(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception error)
        {
            Crashed(error, ThreadAReportNames(error, caughtOn: ThreadNowRunning()));
        }
    }

    private static string ThreadNowRunning() =>
        Thread.CurrentThread.Name
        ?? FormattableString.Invariant($"thread {Environment.CurrentManagedThreadId}");

    private void Crashed(Exception error, string thread)
    {
        if (Interlocked.Exchange(ref _reported, 1) != 0)
        {
            // A second failure raised while the first is being reported. This thread must not return: the
            // runtime ends the process the moment its handler returns, with its own exit code and its own
            // message over the report still being written. The exit below is what ends this wait.
            _processEnding.Wait();
            return;
        }

        var say = Console.Error;
        LastWords.SayTheRunStoppedOn(say, error);
        SayWhatBecameOfTheReport(say, error, thread);
        Environment.Exit(ExitCode);
    }

    // The report is written on a thread of its own and the thread that crashed waits the whole limit for it,
    // so that a step nothing can interrupt - a folder on a disk that has stopped answering, a run that will
    // not answer what tick it reached - costs the report and not the exit. The thread that waits is the one
    // that ends the process, which leaves one way out and no timer to keep alive; and Join is the one wait a
    // dying process cannot starve, because it does not go through the thread pool.
    private void SayWhatBecameOfTheReport(TextWriter say, Exception error, string thread)
    {
        string? folder = null;
        Exception? stopped = null;
        try
        {
            var writing = new Thread(() =>
            {
                try
                {
                    folder = TheReportAndTheMarkerNamingIt(thread, error);
                }
                catch (Exception failed)
                {
                    // The top of the report's own thread: a folder that cannot be made, a disk with nothing
                    // left on it or no memory for what the report needed costs the report alone.
                    stopped = failed;
                }
            })
            {
                Name = "Crash report",
                IsBackground = true,
            };
            writing.Start();
            if (!writing.Join(_limit.Whole))
            {
                say.WriteLine(LastWords.TheReportWasGivenUp);
                return;
            }
        }
        catch (Exception cannot)
        {
            // There was not even enough left to start the report or to take the picture of the run: a
            // process out of memory still says so here, and still ends the way every other crash does.
            LastWords.SayThereIsNoReportBecause(say, cannot);
            return;
        }

        // Join above is a barrier, so whatever the report thread left is what is read here.
        if (stopped is { } failed)
        {
            LastWords.SayThereIsNoReportBecause(say, failed);
            return;
        }

        LastWords.SayTheReportIsIn(say, folder);
    }

    // The marker names the report only once the report is there: a run whose report was given up or refused
    // leaves its marker as it was, so that the next start can still make one from what is on disk. On the
    // report's own thread, so that a disk which has stopped answering costs the report's limit and never the
    // exit.
    private string TheReportAndTheMarkerNamingIt(string thread, Exception error)
    {
        var folder = _report.Write(RunAsItCrashed(), thread, error);
        _marker.ItReportedItselfIn(RunAsItCrashed(), LogFile, folder);
        return folder;
    }

    private CrashedRun RunAsItCrashed() => new(Facts)
    {
        Machine = Machine,
        LastGoodSave = LastGoodSave,
        CommandLog = CommandLog,
        Mods = ModsInTheRun,
    };
}
