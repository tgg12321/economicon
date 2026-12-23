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
            Pump();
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
                _screen is null ? _displayScale : _screen.DisplayScale,
                PixelSize);
            foreach (var view in _views)
            {
                view.Draw(frame);
            }
        }
        finally
        {
            _drawing = false;
            views.Dispose();
            using (OpenZone(FrameZones.Submit))
            {
                // Finish even a partial picture so a failed draw never strands an open command buffer.
                report = _renderer.EndFrame();
                Report.Render = report;
                RecordSubmission(report);
            }
        }

        AttributeCompletedResponse(report);
        return report;
    }

    // A frame of a host that records nothing opens a zone that holds no ring: closing it does nothing and
    // neither opening nor closing it reads the clock (Economicon.Core.Zone).
    private Zone OpenZone(string name) => Profiler is null ? default : Profiler.OpenZone(name);

    // The platform's events, the bindings they resolve to and the orders they became: what the frame knows
    // about the world outside it before it draws anything.
    private void Pump()
    {
        ForgetTheLastFrame();
        _pumpStart = Stopwatch.GetTimestamp();
        _events.NextFrame();
        Bindings.Resolve(_events.Input, WhatTheInterfaceTook());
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
}
