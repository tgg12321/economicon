// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Render;

namespace Mercator.Host;

/// <summary>
/// Looking at the picture the host is showing: reading its pixels here, or writing the frame it last
/// submitted to a file while the frames go on. Neither draws a frame of its own.
/// </summary>
public sealed partial class GameHost
{
    // A host that is never asked for a screenshot starts no capture thread at all; one that is gets the
    // slots PicturesHeldAtOnce asks for, which is also what bounds the memory those captures hold.
    private FrameCaptures? _captures;

    /// <summary>
    /// Sprites the last <see cref="TryCaptureView"/> left out of its picture, because a texture the view made
    /// had not finished reaching the GPU (a frame never waits for an upload). A host whose frames go on draws
    /// the next one; a host that draws only when it is asked to - a served world's - takes the picture again.
    /// </summary>
    public int SpritesTheLastViewPictureSkipped { get; private set; }

    /// <summary>
    /// Whether this host has shown a frame there is a picture of. Asked before <see cref="TryCaptureFrame"/>
    /// by whoever takes a picture of a moment the player chose: a key pressed in the very first frame is read
    /// before anything has been drawn, and that is an answer about the moment rather than a fault.
    /// </summary>
    public bool AFrameHasBeenShown => _frameShown >= 0;

    /// <summary>
    /// How many pictures this host keeps capture storage for. A slot owns the buffer its picture is
    /// downloaded through - a window's worth of pixels - so this is what bounds the memory captures hold, and
    /// a capture asked for while every slot is busy is refused without a frame waiting. Read when the first
    /// capture is asked for, so a game sets it with the rest of its host configuration
    /// (<c>Mercator.Reports.MomentReportLimits.PicturesHeldAtOnce</c>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">It is not positive, which would refuse every capture.</exception>
    public int PicturesHeldAtOnce
    {
        get => _picturesHeldAtOnce;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _picturesHeldAtOnce = value;
        }
    }

    /// <summary>
    /// How many of the pieces capturing this host's own frame needs have had to be made: the thread that
    /// waits each copy, reads the pixels and writes the file, and each slot's download buffer, which is a
    /// whole picture's worth of pixels. A frame that raises this did work that happens once a run, so
    /// whoever must not pay for it in the frame a player is watching prepares it with
    /// <see cref="PrepareOnePieceOfACapture"/> and reads this to see that the frame made nothing
    /// (.claude/rules/performance.md, .claude/rules/visibility.md).
    /// </summary>
    public int PiecesOfACaptureMade => _captures is { } captures ? 1 + captures.DownloadBuffersMade : 0;

    /// <summary>
    /// Makes one of those pieces that has not been made yet, answering whether it had to make one. Nothing is
    /// captured and no frame is drawn, so a caller calls it on the frames before it asks for a picture - one
    /// a frame - until it answers false, after which the frame that asks makes nothing. It throws what SDL
    /// said where a download buffer could not be made, as a capture of that size would have.
    /// </summary>
    public bool PrepareOnePieceOfACapture()
    {
        RequireOwner();
        if (_captures is null)
        {
            // The slots and the thread together: starting the thread is what costs, and a slot without the
            // thread that reads it is no use (FrameCaptures waits for its thread to be running).
            _captures = new FrameCaptures(_app, _picturesHeldAtOnce);
            return true;
        }

        return _screen is null
            ? _captures.PrepareToCapture(_offscreen!)
            : _captures.PrepareToCaptureTheFrameShown(_screen);
    }

    /// <summary>
    /// How many pictures this host has begun writing and not yet closed. A caller that asked for one knows it
    /// is on disk once this is back to none, which is how the time a screenshot took is read from outside the
    /// capture's own thread (.claude/rules/visibility.md). None for a host that has never been asked for one.
    /// </summary>
    public int PicturesBeingWritten => _captures?.CapturesInFlight ?? 0;

    /// <summary>Downloads the last picture into an exactly sized RGBA buffer.</summary>
    public void ReadPixels(Span<byte> pixels)
    {
        RequireOwner();
        if (_screen is null)
        {
            _offscreen!.ReadPixels(pixels);
        }
        else
        {
            _screen.ReadPixels(pixels);
        }
    }

    /// <summary>
    /// Begins writing the frame this host last submitted to <paramref name="path"/> as a PNG, answering
    /// whether a capture was free to take it. No frame is drawn for it: what the host last showed is what the
    /// file gets, at that frame's own pixel size even if the window is resized before it is written.
    /// <paramref name="captured"/> is called on the capture's own thread once the file is complete.
    /// </summary>
    /// <param name="path">Where the PNG is written.</param>
    /// <param name="captured">What the capture tells once the file is complete, on its own thread.</param>
    /// <param name="frame">
    /// Which submitted frame the file holds, so an answer naming the picture names the frame it is of.
    /// </param>
    /// <exception cref="InvalidOperationException">No frame has been drawn to capture.</exception>
    public bool TryCaptureFrame(string path, FrameCaptured captured, out long frame)
    {
        RequireOwner();
        if (_frameShown < 0)
        {
            throw new InvalidOperationException("Draw a frame before capturing one.");
        }

        frame = _frameShown;

        _captures ??= new FrameCaptures(_app, _picturesHeldAtOnce);
        return _screen is null
            ? _captures.TryCapture(_offscreen!, path, captured)
            : _captures.TryCaptureTheFrameShown(_screen, path, captured);
    }

    /// <summary>
    /// Draws one open view on its own, at the pixel size asked for, and begins writing it to
    /// <paramref name="path"/> as a PNG, answering whether a capture was free to take it. The view draws
    /// through the same contract as a hosted frame, from whatever it has already published; no frame waits
    /// for it and the window's own views and subscriptions are left as they were.
    /// </summary>
    /// <param name="view">Which open view to draw. Only that one draws.</param>
    /// <param name="width">Picture width in pixels.</param>
    /// <param name="height">Picture height in pixels.</param>
    /// <param name="clear">What the picture starts as behind the view.</param>
    /// <param name="path">Where the PNG is written.</param>
    /// <param name="captured">What the capture tells once the file is complete, on its own thread.</param>
    /// <param name="frame">Which submitted frame the file holds.</param>
    /// <param name="shownTick">The publication tick that view drew, or null if it drew no publication.</param>
    /// <exception cref="ArgumentException">No open view has that id.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The renderer will not make a target that size.</exception>
    public bool TryCaptureView(
        NamespacedId view, int width, int height, Rgba clear, string path, FrameCaptured captured,
        out long frame, out long? shownTick)
    {
        RequireOwner();
        var draw = DrawOf(view);

        // A capture still in flight is reading the picture it was taken from, and the next one may ask for a
        // different size, so neither a second capture nor a resized target can be served until it is written.
        if (_captures is { CapturesInFlight: > 0 })
        {
            frame = 0;
            shownTick = null;
            return false;
        }

        // The renderer refuses a size it cannot make before anything is allocated for it.
        if (_viewPicture is null || _viewPicture.Width != width || _viewPicture.Height != height)
        {
            var picture = _renderer.CreateOffscreenTarget(width, height);
            _viewPicture?.Dispose();
            _viewPicture = picture;
        }

        // The window frame's report records which views it showed; a capture's own reading is taken out again
        // so the host still reports the frame the window drew.
        var reported = Report.Shown.Count;
        _renderer.BeginFrame(_viewPicture, clear, clears: 1);
        _drawing = true;
        FrameReport report;
        try
        {
            draw(new ViewFrame(
                _renderer, _events.Input, Bindings, Report,
                DisplayScale,
                InterfaceScalePercent,
                (width, height),
                (AtLeastOneUnit(width), AtLeastOneUnit(height)),
                _frameTime));
            shownTick = Report.Shown.Count > reported ? Report.Shown[reported].Tick : null;
        }
        finally
        {
            _drawing = false;
            Report.Shown.RemoveRange(reported, Report.Shown.Count - reported);
            // Finish even a partial picture so a failed draw never strands an open command buffer.
            report = _renderer.EndFrame();
        }

        frame = report.SubmittedFrame;
        SpritesTheLastViewPictureSkipped = report.SpritesSkipped;
        _captures ??= new FrameCaptures(_app, _picturesHeldAtOnce);
        return _captures.TryCapture(_viewPicture, path, captured);
    }

    /// <summary>
    /// Waits until every picture this host began is on disk. A host whose frames go on never needs this: the
    /// capture tells its caller on its own thread. A host that draws only when it is asked to - a served
    /// world's - has nothing to wait behind, so this is how a request that must name a finished file waits
    /// for one.
    /// </summary>
    /// <exception cref="IOException">A picture could not be written, or its caller could not be told.</exception>
    public void WaitForEveryPicture()
    {
        RequireOwner();
        _captures?.WaitForEveryCapture();
    }

    private DrawView DrawOf(NamespacedId view)
    {
        foreach (var open in _views)
        {
            if (open.Id.Equals(view))
            {
                return open.Draw;
            }
        }

        var whatIsOpen = _views.Count == 0
            ? "no view is open"
            : $"open now: {string.Join(", ", _views.Select(open => open.Id.ToString()))}";
        throw new ArgumentException($"No open view is {view}; {whatIsOpen}.", nameof(view));
    }

    // One picture, remade only when a capture asks for a size the last one was not.
    private OffscreenTarget? _viewPicture;

    // One slot: a second would only hold another copy of the same frame, until a game asks for more.
    private int _picturesHeldAtOnce = 1;
}
