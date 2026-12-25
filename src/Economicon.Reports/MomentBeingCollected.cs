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

    private readonly MomentReport _report;
    private readonly RunFacts _run;
    private readonly MachineFacts _machine;
    private readonly RecentLines? _recentLog;

    // One signal a stage, set by the thread that finishes that stage and waited on by the report's own
    // thread. Two handles and not one count, because the picture and the state are told by threads of their
    // own and either may be the first to finish.
    private readonly ManualResetEventSlim _pictureDone = new(false);
    private readonly ManualResetEventSlim _stateDone = new(false);

    // The frame has to start the capture to learn which frame it got, so the capture may finish before the
    // frame has told what it selected. Both tellings count towards the picture's stage and whichever lands
    // second finishes it, or a report would name no frame for a picture sitting beside its manifest.
    private int _pictureTold;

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
        TheStageOfThePictureTold(1);
    }

    /// <summary>
    /// The copy of the world the simulation took at a boundary of its own, handed over on the simulation
    /// thread. The copy is held until <see cref="CollectTheEvidence"/> has written it.
    /// </summary>
    public void StateCopied(StateOfTheMoment state)
    {
        _state = state;
        _stateDone.Set();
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
        if (!_pictureDone.Wait(wait) || !_stateDone.Wait(Left(until)))
        {
            return false;
        }

        _collected = new MomentEvidence
        {
            Note = string.Empty,
            Run = _run,
            Machine = _machine,
            Picture = ThePictureCollected(),
            Save = _report.TheSaveWritten(_state),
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

    /// <summary>Releases the handles the stages were waited on with. The report's folder stays as it is.</summary>
    public void Dispose()
    {
        _pictureDone.Dispose();
        _stateDone.Dispose();
    }

    // What the frame selected, with what became of its file: the selection's own reason stands where it had
    // one, because a request no capture was free for never started a file to fail.
    private PictureOfTheMoment? ThePictureCollected() =>
        _picture is { } selected
            ? selected with { NotWritten = selected.NotWritten ?? _pictureNotWritten }
            : null;

    private void TheStageOfThePictureTold(int tellings)
    {
        if (Interlocked.Add(ref _pictureTold, tellings) >= TellingsOfAPicture)
        {
            _pictureDone.Set();
        }
    }

    // What is left of the whole wait, so the stages share it rather than each having it over again.
    private static TimeSpan Left(long until) =>
        TimeSpan.FromMilliseconds(Math.Max(0, until - Environment.TickCount64));
}
