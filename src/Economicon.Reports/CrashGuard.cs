// SPDX-License-Identifier: AGPL-3.0-only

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

    private readonly string _reportsFolder;
    private readonly TimeProvider _time;
    private readonly Func<long> _tickReached;
    private readonly UnhandledExceptionEventHandler _onUnhandled;
    private int _reported;

    private CrashGuard(string reportsFolder, TimeProvider time, Func<long> tickReached)
    {
        _reportsFolder = reportsFolder;
        _time = time;
        _tickReached = tickReached;
        _onUnhandled = OnUnhandled;
    }

    /// <summary>
    /// Installs the process-wide handler and answers the guard that holds it.
    /// <paramref name="reportsFolder"/> is where each crash gets a folder of its own, made when one is
    /// needed. <paramref name="tickReached"/> is asked, as the report is written, for the tick the
    /// simulation had reached; a program with no simulation yet answers zero.
    /// </summary>
    public static CrashGuard Install(string reportsFolder, TimeProvider time, Func<long> tickReached)
    {
        ArgumentException.ThrowIfNullOrEmpty(reportsFolder);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(tickReached);

        var guard = new CrashGuard(reportsFolder, time, tickReached);
        AppDomain.CurrentDomain.UnhandledException += guard._onUnhandled;
        return guard;
    }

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

    /// <summary>Takes the process-wide handler off again.</summary>
    public void Dispose() => AppDomain.CurrentDomain.UnhandledException -= _onUnhandled;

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

        var folder = CrashReport.Write(_reportsFolder, _time, raisedOn ?? caughtOn, _tickReached(), error);
        Console.Error.WriteLine($"The engine stopped on an unhandled error. Its report is in {folder}.");
        Environment.Exit(ExitCode);
    }
}
