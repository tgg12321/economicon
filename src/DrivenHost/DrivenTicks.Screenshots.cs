// SPDX-License-Identifier: AGPL-3.0-only

// Compiled into the programs that compile DrivenTicks.cs, which says why this folder is no assembly.

using System.Diagnostics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Render;

namespace Economicon.DrivenHost;

// The pictures a control client asks a run for, and what the frames drawn meanwhile cost.
internal sealed partial class DrivenTicks
{
    /// <summary>
    /// Write the frame the run is showing to <paramref name="path"/> and answer that picture with the
    /// identity of the frame it holds. No frame is drawn for it, and frames go on while it is written.
    /// </summary>
    public Screenshotted Screenshot(string path)
    {
        var capture = new Capture();
        var frames = new FrameIntervals(_host);
        var accepted = Stopwatch.GetTimestamp();
        if (!_host.TryCaptureFrame(path, capture.Took, out var frame))
        {
            throw StillBeingWritten();
        }

        // Read before another frame is drawn: the host keeps one report and writes each frame into it, so the
        // tick the captured frame showed is only there until the next frame submits.
        var shownTick = _host.Report.PublicationTick;
        return WaitForTheFile(capture, path, accepted, frames, frame, shownTick);
    }

    /// <summary>
    /// Writes a picture of one open view, drawn on its own at the size asked for, into
    /// <paramref name="path"/>, and answers it with the frame it submitted and the tick that view drew.
    /// The run's frames go on while the file is written; the window's views are left as they were.
    /// </summary>
    public Screenshotted Screenshot(string path, NamespacedId view, int width, int height)
    {
        var capture = new Capture();
        var frames = new FrameIntervals(_host);
        var accepted = Stopwatch.GetTimestamp();
        return !_host.TryCaptureView(view, width, height, _clear, path, capture.Took, out var frame, out var shownTick)
            ? throw StillBeingWritten()
            : WaitForTheFile(capture, path, accepted, frames, frame, shownTick);
    }

    // The frames that carry a capture's download along are drawn here, so the one wait serves either kind,
    // and the frames it draws are the ones the capture is charged with.
    private Screenshotted WaitForTheFile(
        Capture capture, string path, long accepted, FrameIntervals frames, long frame, long? shownTick)
    {
        var waited = Stopwatch.StartNew();

        // A capture of a view submitted a frame of its own: read before the first of this wait's frames is
        // drawn, so no completion falls between two reads with a submission of its own.
        frames.ReadWhatHasCompleted();
        while (!capture.Written)
        {
            if (waited.Elapsed > TimeSpan.FromSeconds(PatienceSeconds))
            {
                throw new InvalidOperationException(
                    $"the screenshot at {path} was not written within five seconds.");
            }

            Draw(_clear);
            frames.ReadWhatHasCompleted();
        }

        // The capture tells of its file just before it frees its place, so an answer sooner than this could have
        // the next screenshot refused; and it is this wait that throws a picture that could not be written.
        _host.WaitForEveryPicture();

        return new Screenshotted(
            capture.Picture,
            frame,
            shownTick,
            Stopwatch.GetElapsedTime(accepted),
            frames.Longest,
            frames.Timed,
            frames.Untimed);
    }

    private static InvalidOperationException StillBeingWritten() =>
        new("a screenshot of this run is still being written.");

    // The GPU completion intervals of the frames the host finished over some stretch of a run: while one
    // capture was in progress, or since a client last asked what frames cost. The renderer keeps only its
    // last FramesInFlight intervals and at most that many retire per submission, so reading after each of
    // them is enough for all of them. A completion that got past one anyway is counted and not read, so a
    // record with a hole in it says so rather than passing for a whole one.
    private sealed class FrameIntervals(GameHost host)
    {
        private long _read = host.CompletedFrame;

        internal TimeSpan Longest { get; private set; }

        internal int Timed { get; private set; }

        internal int Untimed { get; private set; }

        internal void ReadWhatHasCompleted()
        {
            var completed = host.CompletedFrame;
            var oldest = completed - host.FramesInFlight;
            if (_read < oldest)
            {
                Untimed += (int)(oldest - _read);
                _read = oldest;
            }

            while (_read < completed)
            {
                _read++;
                var elapsed = host.CompletedFrameTime(_read);
                Longest = elapsed > Longest ? elapsed : Longest;
                Timed++;
            }
        }

        /// <summary>Starts a fresh stretch at the frames read so far, so the next answer covers only what follows.</summary>
        internal void Forget()
        {
            Longest = TimeSpan.Zero;
            Timed = 0;
            Untimed = 0;
        }
    }

    // The capture thread hands the picture over here; a field of its own rather than a local, so both kinds
    // of screenshot wait the same way.
    private sealed class Capture
    {
        private CapturedFrame _picture;
        private volatile bool _written;

        internal void Took(CapturedFrame picture)
        {
            _picture = picture;
            _written = true;
        }

        internal bool Written => _written;

        internal CapturedFrame Picture => _picture;
    }
}
