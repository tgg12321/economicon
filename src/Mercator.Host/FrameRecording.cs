// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;

namespace Mercator.Host;

/// <summary>The frame thread's side of a recording: which frames are due, and their way off the graphics card.</summary>
internal sealed class FrameRecording : IDisposable
{
    private const long None = -1;

    private readonly App _app;
    private readonly Renderer _renderer;
    private readonly RecordingPlan _plan;
    private readonly VideoRecorder _recorder;
    private readonly FramePixelsArrived _arrived;

    private FrameCaptures? _captures;
    private OffscreenTarget? _picture;
    private bool _ready;
    private TimeSpan? _startedAt;
    private long _lastTaken = None;
    private long _refused = None;

    internal FrameRecording(
        App app, Renderer renderer, RecordingPlan plan, Func<RecordingPlan, VideoEncoder> open, JsonLinesLogger logger)
    {
        _app = app;
        _renderer = renderer;
        _plan = plan;
        _recorder = new VideoRecorder(plan, open, () => _captures?.WaitForEveryCapture(), logger);
        _arrived = (rgba, _, _, number) => _recorder.Write(rgba, number);
    }

    internal RecordingStatus Status => _recorder.Status;

    internal bool IsEnding => _recorder.IsEnding;

    internal bool EndedByItself => _recorder.EndedByItself;

    /// <summary>Makes one of the buffers a recording needs, so that no frame pays for them all.</summary>
    internal bool PrepareOnePiece()
    {
        if (_ready)
        {
            return false;
        }

        if (_captures is null)
        {
            _captures = new FrameCaptures(_app, _plan.Settings.FramesHeldAtOnce);
            return true;
        }

        if (_picture is null)
        {
            _picture = _renderer.CreateOffscreenTarget(_plan.Width, _plan.Height);
            return true;
        }

        _ready = !_captures.PrepareToCapture(_picture);
        return !_ready;
    }

    /// <summary>Takes the frame just drawn where one is due at <paramref name="now"/>, without waiting for anything.</summary>
    internal void Offer(OffscreenTarget? drawn, WindowTarget? shown, TimeSpan now)
    {
        if (_recorder.IsEnding)
        {
            return;
        }

        if (_recorder.EndedByItself)
        {
            Finish();
            return;
        }

        if (PrepareOnePiece() || !_recorder.TakesPictures)
        {
            return;
        }

        _startedAt ??= now;
        var due = (now - _startedAt.Value).Ticks * _plan.Rate / TimeSpan.TicksPerSecond;
        if (due <= _lastTaken)
        {
            return;
        }

        if (_refused != None && _refused != due)
        {
            LeaveOutTheRefused();
        }

        if (TryTake(drawn, shown, due))
        {
            _lastTaken = due;
            _refused = None;
        }
        else
        {
            _refused = due;
        }
    }

    internal void WaitUntilItTakesPictures() => _recorder.WaitUntilItTakesPictures();

    /// <summary>Takes a frame of a run that has no clock to keep, waiting for room.</summary>
    internal void TakeWaiting(OffscreenTarget drawn, long number)
    {
        _captures!.WaitForASlot();
        TryTake(drawn, null, number);
        _lastTaken = number;
    }

    private bool TryTake(OffscreenTarget? drawn, WindowTarget? shown, long number) => shown is null
        ? _captures!.TryCapturePixels(drawn!, number, _arrived, _picture)
        : _captures!.TryCapturePixelsOfTheFrameShown(shown, number, _arrived, _picture);

    private void LeaveOutTheRefused()
    {
        _recorder.Dropped();
        _refused = None;
    }

    internal void Finish()
    {
        var end = Math.Max(_lastTaken, _refused) + 1;
        if (_refused != None)
        {
            LeaveOutTheRefused();
        }

        _recorder.Finish(end);
    }

    internal void Cancel() => _recorder.Cancel();

    internal void Fail(string reason) => _recorder.Fail(reason);

    internal RecordingStatus WaitUntilItIsOver()
    {
        _recorder.WaitUntilItIsOver();
        return Status;
    }

    public void Dispose()
    {
        _recorder.Dispose();
        _captures?.Dispose();
        _picture?.Dispose();
    }
}
