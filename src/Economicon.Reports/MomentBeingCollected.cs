// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Reports;

/// <summary>
/// One moment report being collected: what each thread it touches has told it so far, and the writing of the
/// bundle once they all have (docs/formats/moment-report-file.md).
/// </summary>
/// <remarks>
/// <para>
/// Four threads meet here and none of them waits for another. The frame selects the picture and starts the
/// capture (<see cref="PictureSelected"/>); the capture tells what became of the file on its own thread
/// (<see cref="PictureWritten"/>); the simulation copies the world at a boundary of its own and hands the
/// copy over (<see cref="StateCopied"/>); and a thread the host keeps for reports writes the save, the log
/// and the manifest (<see cref="CollectTheEvidence"/> and <see cref="Published"/>). Nothing here starts a
/// thread of its own.
/// </para>
/// <para>
/// The evidence is split from the note on purpose: the save and the log are written while the player is
/// still typing, and the manifest - the one file whose presence says the report is finished - is written
/// when he submits. So the time a report takes is the collecting and the publishing, and never the typing
/// (goal.md, <i>Performance</i>).
/// </para>
/// </remarks>
public sealed class MomentBeingCollected : IDisposable
{
    // What the frame selected and what became of the file, in whichever order the two threads tell them.
    private const int TellingsOfAPicture = 2;

    /// <summary>What the manifest says of a copy taken before the frame the picture shows was published.</summary>
    private const string TheCopyWasOlderThanThePicture =
        "the copy of the world was taken before the frame this picture shows";

    private readonly MomentReport _report;
    private readonly RunFacts _run;
    private readonly MachineFacts _machine;
    private readonly RecentLines? _recentLog;

    // One signal a stage, set by the thread that finishes that stage and waited on by the report's own
    // thread. Two handles and not one count, because the picture and the state are told by threads of their
    // own and either may be the first to finish.
    private readonly ManualResetEventSlim _pictureDone = new(false);
    private readonly ManualResetEventSlim _stateDone = new(false);

    // Taken to set or release a handle, once a stage and never on a frame: it is what keeps a stage told by
    // the capture or the simulation after the request was given up from reaching a handle that has gone.
    private readonly Lock _handles = new();
    private bool _released;

    private volatile bool _cancelled;

    // The frame has to start the capture to learn which frame it got, so the capture may finish before the
    // frame has told what it selected. Both tellings count towards the picture's stage and whichever lands
    // second finishes it, or a report would name no frame for a picture sitting beside its manifest.
    private int _pictureTold;

    // Whether the state's stage has been answered, which the first telling does and no later one: a copy
    // handed over after it was taken for a moment that is not this one (see StateCopied).
    private bool _stateTold;

    private PictureOfTheMoment? _picture;
    private string? _pictureNotWritten;
    private StateOfTheMoment _state;
    private MomentEvidence? _collected;

    /// <summary>
    /// Begins collecting the moment <paramref name="report"/> will hold, for a run of
    /// <paramref name="run"/> on <paramref name="machine"/>, over the ring the run keeps its recent log in.
    /// </summary>
    /// <param name="report">The folder this moment is collected into, already begun.</param>
    /// <param name="run">What the run had loaded, as the run itself published it.</param>
    /// <param name="machine">The machine the run is on.</param>
    /// <param name="recentLog">
    /// The ring the run's log appends to, or null for a run that keeps none - and then the report holds no
    /// log and says so.
    /// </param>
    public MomentBeingCollected(
        MomentReport report, RunFacts run, MachineFacts machine, RecentLines? recentLog)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(machine);

        _report = report;
        _run = run;
        _machine = machine;
        _recentLog = recentLog;
    }

    /// <summary>
    /// The folder this moment is collected into, which is where a frame writes its picture and how the
    /// player is shown where his report is.
    /// </summary>
    public MomentReport Report => _report;

    /// <summary>
    /// Whether the request was given up. A stage told after that is dropped, and nothing more is written.
    /// </summary>
    public bool Cancelled => _cancelled;

    /// <summary>
    /// Whether the request is still holding the copy of the world the simulation handed it. A copy is a
    /// whole world's stores, the largest thing a report ever holds, so this is what says a request has let
    /// go of one - true from the boundary it was copied at until its save is written or the request is
    /// given up (goal.md, <i>Risks and unknowns</i>).
    /// </summary>
    public bool HoldsTheCopyOfTheWorld
    {
        get
        {
            lock (_handles)
            {
                return _state.Write is not null;
            }
        }
    }

    /// <summary>
    /// What the frame selected to take a picture of, told on the frame thread as the request begins. A
    /// selection that already says why there is no picture - no capture was free, no frame had been drawn -
    /// finishes the picture's stage here, because nothing is coming to finish it later.
    /// </summary>
    public void PictureSelected(PictureOfTheMoment picture)
    {
        _picture = picture;

        // A selection that already says why there is no picture is both tellings at once: no capture is
        // running to tell the other.
        TheStageOfThePictureTold(picture.NotWritten is null ? 1 : TellingsOfAPicture);
    }

    /// <summary>
    /// What became of the picture's own file, told on the capture's thread once it is closed.
    /// <paramref name="notWritten"/> is null where it was written and says why where it was not.
    /// </summary>
    public void PictureWritten(string? notWritten)
    {
        _pictureNotWritten = notWritten;
        if (GivenUp)
        {
            // The capture closes its PNG on its own thread, which can be after the request was given up and
            // its folder removed - and writing the file makes that folder again. Nothing is left to publish
            // it, so what the capture left is litter and goes with the folder it recreated.
            _report.Remove();
            return;
        }

        TheStageOfThePictureTold(1);
    }

    /// <summary>
    /// The copy of the world the simulation took at a boundary of its own, handed over on the simulation
    /// thread. The copy is held until <see cref="CollectTheEvidence"/> has written it.
    /// </summary>
    public void StateCopied(StateOfTheMoment state)
    {
        lock (_handles)
        {
            // A copy handed over after the request was given up is dropped where it arrives: nothing is left
            // to write it, and a world's stores are the largest thing a report ever holds. So is one handed
            // over after the stage was answered: the answer already in the manifest's hands is this report's,
            // and what comes after it was copied for another moment (adversary round 1, F2).
            if (_cancelled || _released || _stateTold)
            {
                return;
            }

            _stateTold = true;
            _state = state;
            _stateDone.Set();
        }
    }

    /// <summary>
    /// Gives the request up: every stage it is waiting at is let go at once, on whichever thread cancels,
    /// and nothing more is collected or published for it. The copy of the world it was holding is dropped by
    /// the report's own thread, which is the only thread that ever reads it.
    /// </summary>
    public void Cancel()
    {
        _cancelled = true;
        Let(_pictureDone);
        Let(_stateDone);
    }

    /// <summary>
    /// Waits for the picture and the state, then writes the save and the log, on the thread the host keeps
    /// for reports. Answers whether both arrived within <paramref name="wait"/>; a request whose evidence
    /// never comes is given up rather than holding that thread for a capture or a simulation that has
    /// stopped answering, and then no report is published.
    /// </summary>
    public bool CollectTheEvidence(TimeSpan wait)
    {
        if (_collected is not null)
        {
            return true;
        }

        var until = Environment.TickCount64 + (long)wait.TotalMilliseconds;

        // Cancelling lets both stages go, so a wait that ended may have ended because the request was given
        // up rather than because its evidence came.
        if (!_pictureDone.Wait(wait) || !_stateDone.Wait(Left(until)) || _cancelled)
        {
            return false;
        }

        var picture = ThePictureCollected();
        _collected = new MomentEvidence
        {
            Note = string.Empty,
            Run = _run,
            Machine = _machine,
            Picture = picture,
            Save = _report.TheSaveWritten(TheCopyThePictureCanBeReadWith(picture, _state)),
            RecentLog = _recentLog is { } ring ? _report.TheRecentLogWritten(ring, Left(until)) : null,
        };

        // The copy is the writing thread's until here and nobody's after it: a world of any size is held no
        // longer than the save it was taken for (goal.md, "Each completed report contains the evidence").
        _state = default;
        return true;
    }

    /// <summary>
    /// Writes the manifest with the note the player submitted, which finishes the report. Run on the same
    /// thread as <see cref="CollectTheEvidence"/>, after it has answered true.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The evidence has not been collected, so the manifest would name files that are not there.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The note is longer than <see cref="MomentReport.MostNoteCharacters"/>.
    /// </exception>
    /// <exception cref="IOException">The manifest cannot be written.</exception>
    public void Published(string note)
    {
        ArgumentNullException.ThrowIfNull(note);
        if (_collected is not { } evidence)
        {
            throw new InvalidOperationException(
                "Collect the evidence before publishing: the manifest says what each piece of it came to.");
        }

        _report.Finish(evidence with { Note = note });
    }

    /// <summary>
    /// Releases everything the request was still holding: the copy of the world, the evidence collected for
    /// a manifest that was never written, and the handles the stages were waited on with. The report's
    /// folder stays as it is: whoever gave the request up decides whether it is a report or litter.
    /// </summary>
    public void Dispose()
    {
        lock (_handles)
        {
            if (_released)
            {
                return;
            }

            _released = true;
            _state = default;
            _collected = null;
            _pictureDone.Dispose();
            _stateDone.Dispose();
        }
    }

    // Whether the request has been given up, by cancellation, failure or the end of the run. Read under the
    // handles' own lock, because a stage told on another thread is what asks.
    private bool GivenUp
    {
        get
        {
            lock (_handles)
            {
                return _cancelled || _released;
            }
        }
    }

    // What the frame selected, with what became of its file: the selection's own reason stands where it had
    // one, because a request no capture was free for never started a file to fail.
    private PictureOfTheMoment? ThePictureCollected()
    {
        if (_picture is not { } selected)
        {
            return null;
        }

        var collected = selected with { NotWritten = selected.NotWritten ?? _pictureNotWritten };
        if (collected.NotWritten is not null)
        {
            // Whatever a capture that failed part way left of the file goes with the request's claim to a
            // picture: a manifest that names no picture must not name bytes a reader would find none in.
            _report.RemoveTheFailedPicture();
        }

        return collected;
    }

    // A copy taken before the publication the picture drew is no state of this moment: the manifest says how
    // far the save stands past what was drawn, and a distance running backwards would say the picture shows a
    // state the save had not reached (docs/formats/moment-report-file.md). Nothing in the engine hands one
    // over, and a game's own copy or a mod's reaches this the same way, so it is refused here rather than
    // written and explained.
    private static StateOfTheMoment TheCopyThePictureCanBeReadWith(
        PictureOfTheMoment? picture, StateOfTheMoment state) =>
        picture?.ShownTick is { } drawn && state.Tick < drawn
            ? new StateOfTheMoment(state.Tick, Write: null, TheCopyWasOlderThanThePicture)
            : state;

    private void TheStageOfThePictureTold(int tellings)
    {
        if (Interlocked.Add(ref _pictureTold, tellings) >= TellingsOfAPicture)
        {
            Let(_pictureDone);
        }
    }

    // A stage let go, unless the request has already released its handles: the capture tells what became of
    // its file on its own thread, which may be after the request was given up and ended.
    private void Let(ManualResetEventSlim stage)
    {
        lock (_handles)
        {
            if (!_released)
            {
                stage.Set();
            }
        }
    }

    // What is left of the whole wait, so the stages share it rather than each having it over again.
    private static TimeSpan Left(long until) =>
        TimeSpan.FromMilliseconds(Math.Max(0, until - Environment.TickCount64));
}
