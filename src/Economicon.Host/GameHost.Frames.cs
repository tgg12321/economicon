// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Render;

namespace Economicon.Host;

/// <summary>The frame path: one pump, one picture, and the completions it attributes.</summary>
public sealed partial class GameHost
{
    /// <summary>
    /// The profiler the frame path records its stages in, under the names <see cref="FrameZones"/> gives
    /// them: set it between frames to see where a frame's CPU time went, and leave it at none - the default -
    /// for a frame that records nothing. A frame opens its zones on the thread that owns the host, so the
    /// profiler is that thread's own.
    /// </summary>
    public Profiler? Profiler { get; set; }

    /// <summary>Pumps events and submits a picture. The report is reused on the next frame.</summary>
    public FrameReport NextFrame(Rgba clear)
    {
        RequireOwner();
        _driver?.CheckFault();
        using (OpenZone(FrameZones.Pump))
        {
            PutAnyPlayerSettingChangeIntoForce();
            ForgetTheLastFrame();
            _pumpStart = Stopwatch.GetTimestamp();
            PumpTheInterface();
        }

        // Opened and closed by hand rather than with using, because the picture is begun inside this zone and
        // only a picture that was begun may be ended: a frame that fails before that leaves this zone
        // unrecorded and the submission below unrun, as it did before the frame recorded anything.
        var views = OpenZone(FrameZones.Views);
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
                WindowUnitSize);
            foreach (var view in _views)
            {
                view.Draw(frame);
            }
        }
        finally
        {
            _drawing = false;
            views.Dispose();
            report = SubmitThePicture();
        }

        // After the views, so a sound a view started in answer to this frame's events is in the samples this
        // frame mixes, and after the picture was submitted, so the GPU works while the frame thread mixes.
        if (_sounding)
        {
            PumpTheSound();
        }

        AttributeCompletedResponse(report);
        return report;
    }

    // Finishes even a partial picture so a failed draw never strands an open command buffer.
    private FrameReport SubmitThePicture()
    {
        using (OpenZone(FrameZones.Submit))
        {
            var report = _renderer.EndFrame();
            Report.Render = report;
            RecordSubmission(report);
            // Capturing a view submits a frame of its own and the renderer keeps one report, so remember
            // which frame the window itself last showed; the report alone can no longer say.
            _frameShown = report.SubmittedFrame;
            return report;
        }
    }

    // A frame of a host that records nothing opens a zone that holds no ring: closing it does nothing and
    // neither opening nor closing it reads the clock (Economicon.Core.Zone).
    private Zone OpenZone(string name) => Profiler is null ? default : Profiler.OpenZone(name);

    // Everything the frame reads before a view draws: the system's events, the input state they make, the
    // bindings they resolve and the orders a press submits.
    private void PumpTheInterface()
    {
        _events.NextFrame();
        var taken = WhatTheInterfaceTook();
        AskTheSystemForText(taken.TextIsBeingTyped);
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

    private long _pumpStart;
    private long _frameShown = -1;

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
