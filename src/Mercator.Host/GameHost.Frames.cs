// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Mercator.Core;
using Mercator.Render;

namespace Mercator.Host;

/// <summary>The frame path: one pump, one picture, and the completions it attributes.</summary>
public sealed partial class GameHost
{
    /// <summary>
    /// The profiler the frame path records its stages in, under the names <c>FrameZones</c> gives them: set
    /// it between frames to see where a frame's CPU time went, and leave it at none - the default - for a
    /// frame that records nothing. A frame opens its zones on the thread that owns the host, so the profiler
    /// is that thread's own. A build with zones compiled out opens none of them whatever this is set to
    /// (<see cref="GameHost"/>, GameHost.Zones.cs).
    /// </summary>
    public Profiler? Profiler { get; set; }

    /// <summary>
    /// The time source a view's own drawing is timed on, so the frame can name the view that took the
    /// longest of it (<see cref="HostFrameReport.SlowestView"/>). The system's, which is the stopwatch the
    /// frame's own numbers come from, unless a test hands in one of its own: a view that is slow has to be
    /// nameable without a wall clock (work/even-frames/plan.json, T4).
    /// </summary>
    internal TimeProvider ViewClock { get; init; } = TimeProvider.System;

    /// <summary>
    /// The frames of this run that went over the budget a capture was armed with, each with the zones that
    /// frame was in, or null until <see cref="CaptureHitchesOver"/> arms one. The frame report carries it
    /// too, so a tool or an agent reads the hitches wherever it reads the frame.
    /// </summary>
    public CapturedHitches? Hitches { get; private set; }

    /// <summary>
    /// Keeps the zones of every frame whose CPU time goes over <paramref name="budget"/>, and switches the
    /// host's profiler on. Armed between frames, before the run starts drawing; a frame that stays inside
    /// the budget then costs the capture one comparison and captures nothing.
    /// </summary>
    /// <param name="budget">What a frame has to pass to be a hitch.</param>
    /// <exception cref="InvalidOperationException">The host has no profiler to record the zones in.</exception>
    public CapturedHitches CaptureHitchesOver(TimeSpan budget)
    {
        RequireOwner();
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(budget, TimeSpan.Zero);
        if (this.Profiler is not { } zones)
        {
            throw new InvalidOperationException(
                "A hitch capture keeps the zones of a slow frame, and this host has no Profiler to record "
                + "them in: set GameHost.Profiler before arming the capture.");
        }

        var hitches = new CapturedHitches(zones, budget);
        this.Hitches = hitches;
        this.Report.Hitches = hitches;
        zones.Capturing = true;
        return hitches;
    }

    /// <summary>
    /// Counts every frame of this run that goes over <paramref name="budget"/> under the cause the frame's
    /// own numbers put it down to, and names the cause of the latest one
    /// (<see cref="FrameNumbers.WhyItWasLate"/>). Armed between frames, at any point of a run; a frame then
    /// costs the counting one judgement over numbers it has already read, and nothing on the heap. Unlike
    /// <see cref="CaptureHitchesOver"/> it needs no profiler and keeps no zones: it says why the frames of a
    /// run were late, not what one slow frame was doing.
    /// </summary>
    /// <param name="budget">What a frame has to stay inside not to be late.</param>
    /// <returns>The counting, which the frame report carries too.</returns>
    public LateFrames CountLateFramesOver(TimeSpan budget)
    {
        RequireOwner();
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(budget, TimeSpan.Zero);

        var late = new LateFrames(budget);
        this.Report.LateFrames = late;
        return late;
    }

    /// <summary>Pumps events and submits a picture. The report is reused on the next frame.</summary>
    public FrameReport NextFrame(Rgba clear)
    {
        RequireOwner();
        PumpTheFrame();
        var report = DrawThePicture(clear);
        OfferTheFrameToTheRecording();
        CloseTheFrame(report);
        return report;
    }

    private void PumpTheFrame()
    {
        _driver?.CheckFault();
        using (OpenThePumpZone())
        {
            PutAnyPlayerSettingChangeIntoForce();
            ForgetTheLastFrame();
            _pumpStart = Stopwatch.GetTimestamp();
            _pausedAtTheStart = GC.GetTotalPauseDuration();
            _processorTime.StartOfTheFrame();
            _frameTime = _recordingClock?.Time ?? Stopwatch.GetElapsedTime(_startedAt);
            PumpTheInterface();
        }
    }

    private FrameReport DrawThePicture(Rgba clear)
    {
        // Opened and closed by hand rather than with using, because the picture is begun inside this zone and
        // only a picture that was begun may be ended: a frame that fails before that leaves this zone
        // unrecorded and the submission below unrun, as it did before the frame recorded anything.
        var views = OpenTheViewsZone();
        BeginPicture(clear);
        _drawing = true;
        FrameReport report;
        try
        {
            var frame = new ViewFrame(
                _renderer, _events.Input, Bindings, Report,
                DisplayScale,
                InterfaceScalePercent,
                PixelSize,
                WindowUnitSize,
                _frameTime);
            Report.SlowestView = DrawEveryView(frame);
        }
        finally
        {
            _drawing = false;
            views.Dispose();
            report = SubmitThePicture();
        }

        return report;
    }

    private void CloseTheFrame(FrameReport report)
    {
        // After the views, so a sound a view started in answer to this frame's events is in the samples this
        // frame mixes, and after the picture was submitted, so the GPU works while the frame thread mixes.
        if (_sounding)
        {
            PumpTheSound();
        }

        FinishTheFrame(report);
    }

    // Every open view, in registration order, each inside a profiler zone of its own and each timed, so a
    // frame says which view took the longest of its drawing. Null where no view drew: a frame with nothing
    // open names no view rather than naming one that cost nothing.
    private SlowestView? DrawEveryView(ViewFrame frame)
    {
        SlowestView? slowest = null;
        foreach (var view in _views)
        {
            using (OpenTheZoneOf(view.Id))
            {
                var started = ViewClock.GetTimestamp();
                view.Draw(frame);
                var cost = ViewClock.GetElapsedTime(started);
                if (slowest is not { } longest || cost > longest.CpuTime)
                {
                    slowest = new SlowestView(view.Id, cost);
                }
            }
        }

        return slowest;
    }

    // What a frame does once its picture is away: attribute the completions the GPU has finished, and judge
    // the frame against the hitch budget. The judging is last, so what a hitch is judged on is the whole host
    // frame - pump, views, submission, sound and attribution. A frame that threw is never judged; the run is
    // ending anyway.
    private void FinishTheFrame(FrameReport report)
    {
        AttributeCompletedResponse(report);
        ReadWhereTheFrameWent(report);
        Report.LateFrames?.FrameClosed(
            report.SubmittedFrame, Report.WhereTheFrameWent, Report.SlowestView);
        this.Hitches?.FrameClosed(
            report.SubmittedFrame,
            Report.WhereTheFrameWent.CpuTime,
            report.WaitedForAFrameInFlight,
            report.WaitedForTheWindowsNextImage);
    }

    // Both the runtime's collection pause and the thread's processor time count from the start of the run, so
    // this frame's share of each is the step since the frame's own clock started, which is why both are
    // marked beside _pumpStart above and not between frames. Read on every frame, whether or not a capture is
    // armed, because the report names the cause of a late frame either way (goal.md, A late frame says why).
    // Nothing here allocates.
    private void ReadWhereTheFrameWent(FrameReport report) =>
        Report.WhereTheFrameWent = new FrameNumbers(
            Stopwatch.GetElapsedTime(_pumpStart),
            report.WaitedForAFrameInFlight,
            report.WaitedForTheWindowsNextImage,
            GC.GetTotalPauseDuration() - _pausedAtTheStart,
            _processorTime.SinceTheStartOfTheFrame());

    // Finishes even a partial picture so a failed draw never strands an open command buffer.
    private FrameReport SubmitThePicture()
    {
        using (OpenTheSubmitZone())
        {
            var report = _renderer.EndFrame();
            Report.Render = report;
            Report.FirstPicture ??= Mercator.Host.FirstPicture.Of(report);
            RecordSubmission(report);
            // Capturing a view submits a frame of its own and the renderer keeps one report, so remember
            // which frame the window itself last showed; the report alone can no longer say.
            _frameShown = report.SubmittedFrame;
            return report;
        }
    }

    // Everything the frame reads before a view draws: the system's events, the input state they make, the
    // bindings they resolve and the orders a press submits.
    private void PumpTheInterface()
    {
        using (OpenTheEventsZone())
        {
            _events.NextFrame();
        }

        var taken = WhatTheInterfaceTook();
        using (OpenTheTextZone())
        {
            AskTheSystemForText(taken.TextIsBeingTyped);
        }

        Bindings.Resolve(_events.Input, taken);
        Report.HostFrame = _events.Input.Frame;
        Report.PumpedFrame = _events.Input.HasPress ? Report.HostFrame : null;
        Report.ResponseFrame = null;
        Report.Shown.Clear();
        CountDroppedEvents();
        if (_events.Input.WindowCloseRequested)
        {
            RequestStop();
        }

        if (!StopRequested)
        {
            _commands?.SubmitWhatWasPressed(Bindings);
        }
    }

    // The per-frame numbers hold only what this frame did, unlike the totals beside them, so each one starts
    // the frame at nothing and the views and the order queue add into them as the frame runs.
    private void ForgetTheLastFrame()
    {
        Report.ResponseLatency = null;
        Report.ResponseSubmission = null;
        Report.SlowestView = null;
        Report.RefusedOrders = 0;
        Report.BindingChanges = 0;
        Report.RowsCompared = 0;
        Report.RowsRebuilt = 0;
    }

    private void BeginPicture(Rgba clear)
    {
        if (_screen is null)
        {
            _renderer.BeginFrame(_offscreen!, clear, clears: 1);
        }
        else
        {
            _renderer.BeginFrame(_screen, clear, clears: 1);
        }
    }

    // Hold each submission's pump start and whether it carried the response to a press until its completion is attributed.
    private void RecordSubmission(FrameReport report)
    {
        var slot = (int)(report.SubmittedFrame % _pumpStarts.Length);
        _pumpStarts[slot] = _pumpStart;
        _carriedResponse[slot] = Report.PumpedFrame is not null && Report.ResponseFrame == Report.HostFrame;
    }

    // The GPU finishes a frame well after the CPU has moved on, and an ordinary frame never waits for its own
    // submission. A response's latency therefore ends at the completion of the submission that carried it, and
    // is published on the first later frame that sees that submission complete.
    private void AttributeCompletedResponse(FrameReport report)
    {
        while (_attributed < report.CompletedFrame)
        {
            _attributed++;
            var slot = (int)(_attributed % _pumpStarts.Length);
            if (_carriedResponse[slot])
            {
                Report.ResponseSubmission = _attributed;
                Report.ResponseLatency = Stopwatch.GetElapsedTime(
                    _pumpStarts[slot], _renderer.CompletedTimestamp(_attributed));
                return;
            }
        }
    }

    private readonly ThreadProcessorTime _processorTime = new();

    private long _pumpStart;
    private TimeSpan _frameTime;
    private long _frameShown = -1;
    private TimeSpan _pausedAtTheStart;

    /// <summary>Drain GPU work between frames and attribute the responses it completes. For measurement only.</summary>
    public void WaitForFrame()
    {
        RequireOwner();
        _renderer.WaitForSubmittedFrames();
        if (Report.Render is { } render)
        {
            AttributeCompletedResponse(render);
        }
    }

    /// <summary>Reads one of the last completed frame intervals, by the frame number the render report gives.</summary>
    public TimeSpan CompletedFrameTime(long frame) => _renderer.CompletedFrameTime(frame);

    /// <summary>
    /// How many frames the renderer keeps in flight, which is also how many of the latest completed intervals
    /// <see cref="CompletedFrameTime"/> still holds. A caller collecting every interval reads them at least
    /// that often, and can say which of them have gone rather than asking for one that has.
    /// </summary>
    public int FramesInFlight => _pumpStarts.Length - 1;

    /// <summary>
    /// The newest GPU completion the renderer has retired, which is the newest frame
    /// <see cref="CompletedFrameTime"/> can be asked about. Zero before any frame has completed.
    /// </summary>
    public long CompletedFrame => Report.Render?.CompletedFrame ?? 0;
}
