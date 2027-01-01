// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace Mercator.Host;

public sealed partial class GameHost
{
    private readonly long _startedAt = Stopwatch.GetTimestamp();
    private FrameRecording? _recording;
    private RecordingStatus? _lastRecording;

    internal Func<RecordingPlan, VideoEncoder>? OpenEncoder { get; init; }

    /// <summary>What a live recording takes its time from, so that a test can hold it.</summary>
    internal TimeProvider PlayersClock { get; init; } = TimeProvider.System;

    /// <summary>How the recording under way stands, or the last one of this host, or null before any.</summary>
    public RecordingStatus? Recording => _recording?.Status ?? _lastRecording;

    /// <summary>
    /// Records what the player sees from the next frames on, until <see cref="StopRecording"/>. It returns at once and
    /// no frame ever waits for it: a file that cannot be written is told by <see cref="Recording"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">A recording is still under way.</exception>
    public void StartRecording(string path, RecordingSettings? settings = null)
    {
        RequireOwner(duringDraw: true);
        BeginRecording(path, settings ?? new RecordingSettings(), framesAskedFor: 0);
    }

    /// <summary>Ends the recording; its file is finished behind the frames that follow. Does nothing without one.</summary>
    public void StopRecording()
    {
        RequireOwner(duringDraw: true);
        _recording?.Finish();
    }

    /// <summary>Gives the recording up and removes what there is of it. Does nothing without one.</summary>
    public void CancelRecording()
    {
        RequireOwner(duringDraw: true);
        _recording?.Cancel();
    }

    /// <summary>Waits for a stopped or cancelled recording's file, for a game about to close.</summary>
    /// <exception cref="InvalidOperationException">No recording was started, or nothing has ended it.</exception>
    public RecordingStatus WaitForTheRecording()
    {
        RequireOwner();
        if (_recording is { } recording)
        {
            if (!recording.IsEnding)
            {
                throw new InvalidOperationException("Stop or cancel the recording before waiting for it.");
            }

            recording.WaitUntilItIsOver();
            PutTheRecordingAway();
        }

        return _lastRecording ?? throw new InvalidOperationException("No recording was started.");
    }

    private FrameRecording BeginRecording(string path, RecordingSettings settings, long framesAskedFor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        RecordingSettings.ThrowIfOutOfRange(settings);
        if (_recording is { Status.IsOver: false })
        {
            throw new InvalidOperationException("A recording is under way: stop it before starting another.");
        }

        var plan = RecordingPlan.For(path, settings, PixelSize, framesAskedFor);
        PutTheRecordingAway();
        _recording = new FrameRecording(
            _app, _renderer, plan, OpenEncoder ?? (wanted => VideoEncoders.Open(wanted, _logger)), _logger);
        return _recording;
    }

    private void OfferTheFrameToTheRecording()
    {
        if (_recording is not { } recording)
        {
            return;
        }

        if (recording.Status.IsOver)
        {
            PutTheRecordingAway();
        }
        else
        {
            recording.Offer(_offscreen, _screen, PlayersClock.GetElapsedTime(0));
        }

        Report.Recording = Recording;
    }

    private void PutTheRecordingAway()
    {
        if (_recording is not { } recording)
        {
            return;
        }

        recording.Dispose();
        _lastRecording = recording.Status;
        _recording = null;
        Report.Recording = _lastRecording;
    }

    private void FinishTheRecordingBeforeClosing()
    {
        _recording?.Finish();
        _recording?.WaitUntilItIsOver();
        PutTheRecordingAway();
    }
}
