// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace Economicon.Moments;

/// <summary>
/// What a press would otherwise make in the one frame it is read in, made over the frames before it instead:
/// the folder the reports go in, the thread a picture is written on, the buffer a whole window of pixels
/// comes back through, one picture taken and let go, the note box built, bound, restyled in its theme, laid
/// out and its pointer path walked, and the window told that text is being typed. The first press of a run used to make all of it
/// where the player was watching (work/moment-report-frame/goal.md, <c>Done when</c>).
/// </summary>
/// <remarks>
/// A piece a frame, so no frame of the preparation costs what the press used to, and counted rather than
/// timed: what a frame had to make is the same on a quiet PC and on one a game is running on, where a time is
/// not (.claude/rules/performance.md).
/// </remarks>
public sealed partial class MomentReporting
{
    // Whether everything a press would otherwise make has been made. Latched, so a prepared report pays one
    // predicate a frame and takes no lock: a slot a capture holds already has the buffer that capture needed,
    // so "nothing left to make" is never a busy slot hiding work (GameHost.PrepareOnePieceOfACapture).
    private bool _thePressIsPreparedFor;

    /// <summary>
    /// The one capture slot the preparation's warm-up picture holds while the capture's own thread writes
    /// it, over the slots a run's reports keep for themselves
    /// (<c>Economicon.Reports.MomentReportLimits.PicturesHeldAtOnce</c>). It costs a window's worth of
    /// pixels, made before the first press like every other piece, and it is what keeps a press that lands
    /// in those frames from finding no capture free (<see cref="TakeOnePictureAhead"/>).
    /// </summary>
    internal const int TheWarmUpPicturesOwnSlot = 1;

    // Whether a picture has been taken and let go before any press. Latched, because the picture a press
    // takes is one of these too: a press that came before this piece took its own and left nothing to
    // prepare (TheFrameTheWindowLastShowed).
    private bool _onePictureWasTakenAhead;

    /// <summary>
    /// How many pieces of the work a report needs only once have had to be made: the folder the reports go
    /// in, the thread a picture is written on, the buffer its pixels come back through, one picture taken and
    /// let go, the note box built, bound, restyled, laid out and its pointer path walked, and the window told
    /// that text is being typed.
    /// A frame that raises this did one-time work, and a press frame that raises it did it where the
    /// player is watching, which is the hitch <see cref="WhatTheReportTook"/> prepares against over the
    /// frames before a press (.claude/rules/performance.md, .claude/rules/visibility.md).
    /// </summary>
    public int OneTimePiecesMade =>
        _requests.PiecesOfTheWayAReportBeginsMade
        + _host.PiecesOfACaptureMade
        + (_onePictureWasTakenAhead ? 1 : 0)
        + _box.PiecesOfTheBoxMade
        + _host.PiecesOfTheSystemsTextInputMade;

    /// <summary>
    /// Whether everything a press would otherwise make in its own frame has been made, so the next press
    /// makes none of it. False until the frames before a press have made the last piece.
    /// </summary>
    public bool ThePressIsPreparedFor => _thePressIsPreparedFor;

    /// <summary>
    /// The longest one of those pieces took to make, which is what preparing them ahead costs the frame each
    /// lands in. The frames they land in are a run's first, before anything has been pressed, and each makes
    /// at most one, so this is the whole of what one frame pays for the preparation - told apart from
    /// whatever else that frame did, which the frame's own time cannot do.
    /// </summary>
    public TimeSpan TheLongestPieceTookToMake { get; private set; }

    // One piece of the work a press would otherwise do in its own frame, taken here instead: a frame of the
    // idle report path makes at most one of them, so none of those frames costs what a press used to and the
    // press that follows them makes nothing (work/moment-report-frame/goal.md, "Done when"; progress.md, T3).
    //
    // Before the frame's keys are read, so a press landing in the same frame finds its work already done
    // rather than sharing the frame with the piece this made.
    private void PrepareOnePieceOfWhatAPressNeeds()
    {
        if (_thePressIsPreparedFor)
        {
            return;
        }

        // Not while a box is over the game. Each piece puts back what it walked, which is right for a box no
        // one is looking at and wrong for the one a player is typing in: the walk of the focus path leaves
        // the keyboard on nothing (NoteBox.GiveTheFieldTheKeyboardAhead), and that takes it off his field,
        // after which the window is no longer told text is being typed and the letters the system sends are
        // dropped. A press that opened a box built ahead leaves the box's own pieces unmade - the build that
        // the other way round would have ended them did not run (NoteBox.PutItOnView) - so the frames of that
        // box are exactly where this had to be stopped. What is left is made again once the box has closed.
        if (_box.IsOpen)
        {
            return;
        }

        // The clock is read only while there is something left to prepare, so a warmed frame reads none. It
        // is the one number that says whether preparing ahead traded a press's hitch for another frame's,
        // which the time of the frame it lands in cannot: a run's first frames make the content's own GPU
        // resources too.
        var at = Stopwatch.GetTimestamp();
        var onePieceWasMade = MakeOnePieceOfWhatAPressNeeds();
        var took = Stopwatch.GetElapsedTime(at);
        _thePressIsPreparedFor = !onePieceWasMade;
        if (onePieceWasMade && took > this.TheLongestPieceTookToMake)
        {
            this.TheLongestPieceTookToMake = took;
        }
    }

    // In the order a press itself walks them, one of them a frame: the request begun, the picture taken, the
    // box opened and the window told that text is being typed (WhatThePressItselfDoes, GameHost.NextFrame).
    private bool MakeOnePieceOfWhatAPressNeeds()
    {
        if (_requests.PrepareTheWayAReportBegins()
            || _host.PrepareOnePieceOfACapture()
            || TakeOnePictureAhead())
        {
            return true;
        }

        var (width, height) = _host.Size;
        return _box.PrepareOnePiece(width, height) || _host.PrepareTheSystemsTextInput();
    }

    // The picture of the frame the window last showed, taken whole and let go: the views the frame drew read
    // and the capture begun, each of which costs the frame it is first done in milliseconds the ones after it
    // do not, and the press used to be where that fell.
    // The file goes as soon as the capture's own thread has written it, so nothing but the frames before a
    // press ever sees it (MomentRequests.RemoveThePreparedPicture).
    //
    // Nothing is taken before a frame has been shown, there being no picture to take; the frames that follow
    // take it, and the box's own pieces come after this one and hold the preparation open until it is taken.
    //
    // It holds a capture slot while its own thread writes it, and that slot is the host's own
    // (TheWarmUpPicturesOwnSlot) and not one of the slots a run's reports keep: a press landing in those few
    // frames - the fourth of the run to about the ninth - still finds a capture free and takes the picture of
    // the frame it was pressed on. A second press inside the first report's write is still told no capture
    // was free, which is the run's own limit and not this piece's.
    private bool TakeOnePictureAhead()
    {
        if (_onePictureWasTakenAhead || !_host.AFrameHasBeenShown)
        {
            return false;
        }

        _onePictureWasTakenAhead = true;

        // The views the frame drew, read and thrown away: the press reads them into an array of its own
        // beside the capture, and reading the first one of a run costs the frame it is read in about as much
        // as beginning the capture does (progress.md, T7).
        _ = TheViewsThatFrameDrew();
        _ = _host.TryCaptureFrame(
            _requests.TheFilePreparedPictureGoesIn, _ => _requests.RemoveThePreparedPicture(), out _);
        return true;
    }
}
