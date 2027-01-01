// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Mercator.Render;

namespace Mercator.Host;

public sealed partial class GameHost
{
    private const int MillisecondsBetweenLooksAtTheGame = 1;

    private RecordingClock? _recordingClock;
    private TimeSpan _simulatedTo;
    private long _ticksOwedTimesASecond;
    private bool _firstTickIsOwed = true;

    /// <summary>
    /// Draws and records a run of frames at a fixed step of time, as fast as they can be drawn and the same on every
    /// run: a frame's time comes from its number, and each is drawn again until nothing it shows is still on its way.
    /// </summary>
    /// <returns>How it ended. A file that could not be written is told here and not thrown.</returns>
    /// <exception cref="InvalidOperationException">
    /// The host has a window, or its simulation was not started with a <see cref="RecordingClock"/>.
    /// </exception>
    public RecordingStatus RecordFrames(FramesToRecord frames, CancellationToken cancel = default)
    {
        RequireOwner();
        ArgumentNullException.ThrowIfNull(frames);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frames.Frames, nameof(frames));
        ThrowIfTimeIsNotOurs();

        var usual = _offscreen!;
        var recording = BeginRecording(frames.Path, frames.Settings, frames.Frames);
        try
        {
            DrawAtTheSizeOf(recording.Status);
            while (recording.PrepareOnePiece())
            {
            }

            recording.WaitUntilItTakesPictures();
            DrawEveryFrame(frames, recording, cancel);
            return recording.WaitUntilItIsOver();
        }
        finally
        {
            recording.Cancel();
            PutTheRecordingAway();
            if (!ReferenceEquals(_offscreen, usual))
            {
                _offscreen!.Dispose();
                _offscreen = usual;
                _frameShown = -1;
            }
        }
    }

    private void ThrowIfTimeIsNotOurs()
    {
        if (_screen is not null)
        {
            throw new InvalidOperationException(
                "A host with a window keeps the player's time: record it with StartRecording, or make a host without one.");
        }

        if (_driver is not null && _recordingClock is null)
        {
            throw new InvalidOperationException(
                "This simulation runs by the PC's clock: start it with a RecordingClock to record its frames.");
        }

        _recordingClock ??= new RecordingClock();
    }

    private void DrawAtTheSizeOf(in RecordingStatus video)
    {
        if (_offscreen!.Width != video.Width || _offscreen.Height != video.Height)
        {
            _offscreen = _renderer.CreateOffscreenTarget(video.Width, video.Height);
        }
    }

    private void DrawEveryFrame(FramesToRecord frames, FrameRecording recording, CancellationToken cancel)
    {
        var clock = _recordingClock!;
        var start = clock.Time;
        var patience = TimeSpan.FromSeconds(frames.Settings.LongestWaitSeconds);
        for (var number = 0L; number < frames.Frames && !StopRequested && !recording.EndedByItself; number++)
        {
            var time = start + TimeOf(number, frames.Settings.PicturesPerSecond);
            clock.MoveTo(time);
            frames.BeforeFrame?.Invoke(number, time);
            var missing = WhatKeptTheFrameBack(frames, time, patience, cancel);
            if (cancel.IsCancellationRequested)
            {
                recording.Cancel();
                return;
            }

            if (missing is not null)
            {
                recording.Fail(string.Create(
                    CultureInfo.InvariantCulture, $"Frame {number} was not whole after {patience.TotalSeconds} s: {missing}"));
                return;
            }

            recording.TakeWaiting(_offscreen!, number);
            Report.Recording = recording.Status;
            frames.Progress?.Invoke(recording.Status);
            clock.MoveTo(start + TimeOf(number + 1, frames.Settings.PicturesPerSecond));
        }

        recording.Finish();
    }

    private static TimeSpan TimeOf(long number, int picturesPerSecond) =>
        TimeSpan.FromTicks(number * TimeSpan.TicksPerSecond / picturesPerSecond);

    private string? WhatKeptTheFrameBack(
        FramesToRecord frames, TimeSpan time, TimeSpan patience, CancellationToken cancel)
    {
        const string TheSimulation = "the simulation did not run the ticks it calls for.";
        if (_driver is { } stepped && !stepped.StepAndSettle(TicksUpTo(time), patience))
        {
            return TheSimulation;
        }

        PumpTheFrame();
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            if (_driver is { } settled && !settled.StepAndSettle(0, patience))
            {
                return TheSimulation;
            }

            Report.Shown.Clear();
            var report = DrawThePicture(frames.Clear);
            if (WhatIsMissing(report, frames) is not { } missing)
            {
                CloseTheFrame(report);
                return null;
            }

            AttributeCompletedResponse(report);
            var left = patience - Stopwatch.GetElapsedTime(started);
            if (left <= TimeSpan.Zero)
            {
                return missing;
            }

            _renderer.WaitForArrivals(left);
            if (!_renderer.IsAnythingArriving && cancel.WaitHandle.WaitOne(MillisecondsBetweenLooksAtTheGame))
            {
                return null;
            }
        }
    }

    /// <summary>A picture that could not be loaded never comes, so what is drawn without it is as whole as it gets.</summary>
    private string? WhatIsMissing(FrameReport report, FramesToRecord frames)
    {
        if (_renderer.IsAnythingArriving)
        {
            return "textures or meshes are still on their way to the graphics card, or a view sends new ones every time it draws.";
        }

        if (report.TexturesFailed == 0 && report.SpritesSkipped + report.MeshInstancesSkipped > 0)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{report.SpritesSkipped} sprites and {report.MeshInstancesSkipped} meshes were not ready to draw.");
        }

        return frames.StillWaitingFor?.Invoke();
    }

    private long TicksUpTo(TimeSpan time)
    {
        var rate = _driver!.SpeedAsked;
        _ticksOwedTimesASecond += (time - _simulatedTo).Ticks * rate;
        _simulatedTo = time;
        var (ticks, left) = Math.DivRem(_ticksOwedTimesASecond, TimeSpan.TicksPerSecond);
        _ticksOwedTimesASecond = left;
        if (rate > 0 && _firstTickIsOwed)
        {
            _firstTickIsOwed = false;
            ticks++;
        }

        return ticks;
    }
}
