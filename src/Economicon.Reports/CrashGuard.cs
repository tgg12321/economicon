// SPDX-License-Identifier: AGPL-3.0-only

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
    private readonly UnhandledExceptionEventHandler _onUnhandled;
    private CrashFacts _facts = new();
    private MachineFacts _machine = new();
    private string? _lastGoodSave;
    private CommandLogBeingWritten? _commandLog;
    private int _worldFaulted;
    private int _reported;

    private CrashGuard(CrashReport report)
    {
        _report = report;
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
        }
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
        }
    }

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

        var guard = new CrashGuard(new CrashReport(reportsFolder, time, tickReached, recentLog))
        {
            // Read here and not after the error: it asks the operating system questions and, on macOS,
            // starts a program of its own, neither of which a dying process can be relied on to manage.
            Machine = MachineFacts.OfThisMachine(),
        };
        AppDomain.CurrentDomain.UnhandledException += guard._onUnhandled;
        return guard;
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
            Crashed(error, NameOf(kind), ThreadOfAFailingChunk(error));
        }
    }

    /// <summary>Takes the process-wide handler off again and gives up what the report held ready.</summary>
    public void Dispose()
    {
        AppDomain.CurrentDomain.UnhandledException -= _onUnhandled;
        _report.Dispose();
    }

    internal static string NameOf(EngineThread kind) => kind switch
    {
        EngineThread.Frame => "frame",
        EngineThread.Simulation => "simulation",
        EngineThread.JobWorker => "job worker",
        EngineThread.Background => "background task",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The engine starts no such thread."),
    };

    // A chunk that threw on a worker has its failure thrown again on the thread that made the parallel call,
    // so the thread the report names is the worker's and not the one that caught it.
    private static string? ThreadOfAFailingChunk(Exception error) =>
        JobScheduler.ThreadOfTheFailingChunk(error) > 0 ? NameOf(EngineThread.JobWorker) : null;

    // The backstop: the runtime raises this for an error that escaped a thread nobody wrapped - a mod's own
    // thread, a library's - and then ends the process itself, so the report has to be written here. It never
    // reaches a stack overflow or an access violation, which the runtime does not raise it for
    // (https://learn.microsoft.com/en-us/dotnet/api/system.appdomain.unhandledexception).
    private void OnUnhandled(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception error)
        {
            Crashed(error, ThreadNowRunning(), ThreadOfAFailingChunk(error));
        }
    }

    private static string ThreadNowRunning() =>
        Thread.CurrentThread.Name
        ?? FormattableString.Invariant($"thread {Environment.CurrentManagedThreadId}");

    private void Crashed(Exception error, string caughtOn, string? raisedOn)
    {
        if (Interlocked.Exchange(ref _reported, 1) != 0)
        {
            return;
        }

        var run = new CrashedRun(Facts)
        {
            Machine = Machine,
            LastGoodSave = LastGoodSave,
            CommandLog = CommandLog,
        };
        var folder = _report.Write(run, raisedOn ?? caughtOn, error);
        Console.Error.WriteLine($"The engine stopped on an unhandled error. Its report is in {folder}.");
        Environment.Exit(ExitCode);
    }
}
