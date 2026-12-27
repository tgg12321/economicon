// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Economicon.Core;

namespace Economicon.Reports;

/// <summary>
/// The moment reports a run has outstanding: what a press is allowed to start, and what becomes of a request
/// that is cancelled, that fails or that is still collecting when the game ends
/// (<see cref="MomentReportLimits"/>, goal.md, "Reports are portable and completion is unambiguous").
/// </summary>
/// <remarks>
/// <para>
/// A press asks for a request and is either given one or told why not, in the time it takes to count what is
/// already collecting: a refusal makes no folder and writes nothing, so a frame is never held and no
/// request's evidence can reach another's folder. What is given out is the request itself
/// (<see cref="MomentBeingCollected"/>), which the frame, the capture and the simulation tell their stages
/// to.
/// </para>
/// <para>
/// One thread of its own takes the steps of every request in the order they were asked for: it waits for a
/// request's evidence, writes the save and the log, and writes the manifest when the note is submitted. A
/// request whose evidence never comes is given up within <see cref="MomentReportLimits.EvidenceWait"/>, so a
/// stage that has stopped answering holds that thread no longer than that and never the frame.
/// </para>
/// <para>
/// A request that does not reach a manifest leaves nothing behind. Cancelling lets go of every stage it was
/// waiting at, drops the copy of the world it was holding and removes its folder; a failure does the same
/// and says which stage failed and what the system said. So a folder in the reports folder either holds a
/// manifest or belongs to a request still collecting, and a listing counts neither by mistake.
/// </para>
/// </remarks>
public sealed partial class MomentRequests : IDisposable
{
    /// <summary>The stage a request that never got its picture and its copy of the world failed at.</summary>
    private const string TheEvidence = "the evidence";

    /// <summary>The stage a request that collected everything and could not be finished failed at.</summary>
    private const string TheManifest = "the manifest";

    private readonly string _reportsFolder;
    private readonly TimeProvider _time;
    private readonly MomentReportLimits _limits;
    private readonly RecentLines? _recentLog;
    private readonly Func<string, Stream>? _newFileInTheReport;

    // Whether the folder the reports go in has been made, by the preparation or by the first press that
    // asked for a report. Latched: the press makes that folder itself where nothing prepared it, and a
    // caller preparing a piece a frame has nothing left to make once either has.
    private bool _theWayAReportBeginsWasMade;

    // One filter for the run, not one per report: a secret is handed over as the run comes by it - a control
    // server's token is made long after the first press could happen - and every report written afterwards
    // has to know it (see KeepOutOfReports).
    private readonly PrivateText _private = PrivateText.OfThisMachine();

    // What the frame thread and the report thread share: which requests are outstanding and the steps still
    // to take. Held for a handover alone, and for the one folder a press makes, never while a file is
    // written.
    private readonly Lock _gate = new();
    private readonly List<Collecting> _outstanding = [];
    private readonly Queue<Step> _steps = new();

    // Read by whichever thread shows the player what became of his report, so it is a queue of its own and
    // taking from it never waits on a report being written.
    private readonly ConcurrentQueue<MomentThatEnded> _ended = new();

    // One release a step, and one more at shutdown, which is the only release the loop finds no step behind
    // and so the one that ends it.
    private readonly SemaphoreSlim _toDo = new(0);
    private readonly Thread _thread;

    private bool _stopping;
    private bool _disposed;

    /// <summary>
    /// The reports a run writes under <paramref name="reportsFolder"/>, stamped from
    /// <paramref name="time"/>, within <paramref name="limits"/>, over the ring the run keeps its recent log
    /// in.
    /// </summary>
    /// <param name="reportsFolder">The folder a report's own folder is made in, as a crash report's is.</param>
    /// <param name="time">The clock a report's id is stamped from.</param>
    /// <param name="limits">What the run will spend on reports.</param>
    /// <param name="recentLog">
    /// The ring the run's log appends to (<see cref="MomentReportLimits.NewRecentLog"/>), or null for a run
    /// that keeps none - and then a report holds no log and says so.
    /// </param>
    public MomentRequests(
        string reportsFolder, TimeProvider time, MomentReportLimits limits, RecentLines? recentLog)
        : this(reportsFolder, time, limits, recentLog, newFileInTheReport: null)
    {
    }

    // The seam the tests write a report through, as MomentReport.Begun has one: no real file system can be
    // made to refuse every write on every system the engine builds for, and the manifest failing is the one
    // failure that decides whether a request ends published or failed.
    internal MomentRequests(
        string reportsFolder,
        TimeProvider time,
        MomentReportLimits limits,
        RecentLines? recentLog,
        Func<string, Stream>? newFileInTheReport)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportsFolder);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(limits);

        _reportsFolder = reportsFolder;
        _time = time;
        _limits = limits;
        _recentLog = recentLog;
        _newFileInTheReport = newFileInTheReport;
        _thread = new Thread(TakeTheSteps)
        {
            IsBackground = true,
            Name = "economicon:moment-reports",
        };
        _thread.Start();
    }

    /// <summary>How many requests are collecting now, which is what a press is counted against.</summary>
    public int HowManyAreCollecting
    {
        get
        {
            lock (_gate)
            {
                return _outstanding.Count;
            }
        }
    }

    /// <summary>
    /// How many pictures the host keeps capture storage for, which is the bound on the memory a run's
    /// captures hold (<see cref="MomentReportLimits.PicturesHeldAtOnce"/>).
    /// </summary>
    public int PicturesHeldAtOnce => _limits.PicturesHeldAtOnce;

    /// <summary>
    /// How many pieces of the way a report begins have had to be made, which is the one folder the reports
    /// go in. A frame that raises this made that folder, which is disk in the frame a player is watching, so
    /// whoever must not pay for it there calls <see cref="PrepareTheWayAReportBegins"/> on a frame before the
    /// press and reads this to see that the press made nothing (.claude/rules/performance.md).
    /// </summary>
    public int PiecesOfTheWayAReportBeginsMade => _theWayAReportBeginsWasMade ? 1 : 0;

    /// <summary>
    /// Makes that piece where it has not been made, answering whether it had to: the folder the reports go
    /// in, made here rather than by the first press that asks for one. No report is begun and nothing is
    /// written into the folder, so a caller calls it on a frame before the press and the press that follows
    /// makes nothing. A folder that cannot be made is left to the press, which refuses that press with the
    /// system's own reason as it did before.
    /// </summary>
    /// <remarks>
    /// Called from the thread the press is read on, as <see cref="TryBegin"/> is, and takes no lock for that
    /// reason: the one field it latches is that thread's.
    /// </remarks>
    public bool PrepareTheWayAReportBegins()
    {
        if (_theWayAReportBeginsWasMade)
        {
            return false;
        }

        _theWayAReportBeginsWasMade = true;

        // Begun and not thrown: a reports folder that cannot be made is a refusal a press is told, never an
        // error out of a frame that was only preparing (TryMakeTheFolder).
        try
        {
            Directory.CreateDirectory(_reportsFolder);
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }

        return true;
    }

    /// <summary>
    /// Begins one request and answers it, or answers false with the reason there is none. Called where the
    /// press is read: a refusal costs the count of what is already collecting and nothing else, and the
    /// request it answers is what every stage is told to.
    /// </summary>
    /// <param name="run">What the run has loaded, as the run itself publishes it.</param>
    /// <param name="machine">The machine the run is on.</param>
    /// <param name="request">The request begun, or null where there is none.</param>
    /// <param name="refused">Why there is no request, or null where there is one.</param>
    public bool TryBegin(
        RunFacts run,
        MachineFacts machine,
        [NotNullWhen(true)] out MomentBeingCollected? request,
        [NotNullWhen(false)] out string? refused)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(machine);

        lock (_gate)
        {
            if (_stopping)
            {
                request = null;
                refused = "the game is closing, so no report can be collected now";
                return false;
            }

            if (_outstanding.Count >= _limits.Outstanding)
            {
                request = null;
                refused = AllThisRunCollectsAtOnce(_limits.Outstanding);
                return false;
            }

            if (!TryMakeTheFolder(out var report, out refused))
            {
                request = null;
                return false;
            }

            var collecting = new Collecting(
                report, new MomentBeingCollected(report, run, machine, _recentLog));
            _outstanding.Add(collecting);
            Enqueue(collecting, StepOfARequest.Collect, note: null);
            request = collecting.Request;
            refused = null;
            return true;
        }
    }

    /// <summary>
    /// Takes the note the player submitted and finishes the report with it, on the report's own thread. A
    /// request that has already ended - cancelled, or failed at a stage - takes no note and nothing happens.
    /// </summary>
    public void Submit(MomentBeingCollected request, string note)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(note);

        lock (_gate)
        {
            if (Find(request) is { } collecting)
            {
                Enqueue(collecting, StepOfARequest.Publish, note);
            }
        }
    }

    /// <summary>
    /// Gives a request up: every stage it is waiting at is let go at once, the copy of the world it was
    /// holding goes, its folder is removed and no report is published. Called where the player cancels, on
    /// whichever thread reads that.
    /// </summary>
    public void Cancel(MomentBeingCollected request)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (_gate)
        {
            if (Find(request) is not { } collecting)
            {
                return;
            }

            // Told under the lock, so the report thread cannot have ended and released this request between
            // finding it and letting its stages go. The wait it is in ends on the telling and not on the
            // step that follows, which is what makes cancelling immediate.
            collecting.Request.Cancel();
            Enqueue(collecting, StepOfARequest.Cancel, note: null);
        }
    }

    /// <summary>
    /// Takes what became of one request that has ended, oldest first, and answers false when none is
    /// waiting. Read where the player is shown his report's place or told why there is none; it never waits
    /// on a report being written.
    /// </summary>
    public bool TryTakeWhatEnded([NotNullWhen(true)] out MomentThatEnded? ended) =>
        _ended.TryDequeue(out ended);

    /// <summary>
    /// Ends every request still collecting and the thread they were collected on. Each is given up as a
    /// cancellation would give it up, so no copy of a world and no half-written report outlives the run.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        lock (_gate)
        {
            _stopping = true;
            foreach (var collecting in _outstanding)
            {
                collecting.Request.Cancel();
                Enqueue(collecting, StepOfARequest.Cancel, note: null);
            }

            // The one release with no step behind it: the loop reaches it only once every step above has
            // been taken, and that is where it ends.
            _toDo.Release();
        }

        _thread.Join();
        _toDo.Dispose();
    }

    /// <summary>
    /// Keeps <paramref name="secret"/> out of every report this run writes from here on. A run hands over the
    /// token its control server's clients carry, which is the whole of a caller's authority over the world
    /// and which no report may hold (goal.md, "Reports are portable and completion is unambiguous"); a crash
    /// report is told the same through <see cref="CrashGuard.KeepOutOfReports"/>. The token reaches a report
    /// through the copy of the run's own log, and so is replaced in the manifest, in the note the player
    /// typed and in that copy alike (docs/formats/moment-report-file.md, "What a report never holds").
    /// </summary>
    public void KeepOutOfReports(string secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        _private.AlsoNever(secret);
    }

    // The folder is made on the thread that asked for the report and under the lock the report thread takes
    // for its handovers: it is one directory, and the alternative is a reservation to unwind every time the
    // disk refuses one.
    private bool TryMakeTheFolder(
        [NotNullWhen(true)] out MomentReport? report, [NotNullWhen(false)] out string? refused)
    {
        // Whether it succeeds or not, the way a report begins has been walked here: a caller preparing a
        // piece a frame has nothing left to make once a press has made its own folder.
        _theWayAReportBeginsWasMade = true;
        try
        {
            report = _newFileInTheReport is { } newFile
                ? MomentReport.Begun(_reportsFolder, _time, newFile, _private)
                : MomentReport.Begun(_reportsFolder, _time, _private);
            refused = null;
            return true;
        }
        catch (IOException failed)
        {
            report = null;
            refused = $"the report folder could not be made: {failed.Message}";
            return false;
        }
        catch (UnauthorizedAccessException failed)
        {
            report = null;
            refused = $"the report folder could not be made: {failed.Message}";
            return false;
        }
    }
}
