// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>What a pass of the scene leaves behind for a report, a test and the row's own verdict to read.</summary>
/// <remarks>
/// Everything here waits for the jump to stand before it reads a number: the measured frames are a fraction of
/// the jump and the row would otherwise report a median over the part of it they covered, and a tick the jump
/// never reached. The wait is after the pass, where <c>econ bench</c> reads these, so no frame pays for it.
/// </remarks>
internal sealed partial class ReplayScrubLoad
{
    private const int Percent = 100;


    /// <summary>
    /// The bytes the frames drawn while the jump ran allocated on the frame thread, which the row's own
    /// zero-byte rule is about (.claude/rules/performance.md). The bench counts the same thing over its
    /// measured window; this is what a caller running the frames itself reads.
    /// </summary>
    internal long BytesTheFrameThreadAllocated => _frameThreadBytes;

    /// <summary>The frames the pass has run, the setup's forgotten.</summary>
    internal long FramesRun => _framesRun;

    /// <summary>
    /// Whether the tools hold the playback where it stands, which the setup asks them for on their own hold
    /// button: a run going on at its own rate would play ticks of its own beside the jump.
    /// </summary>
    internal bool PlaybackIsHeld => _controls.Paused;

    /// <summary>The characters of the scrubber panel the last frame drew.</summary>
    internal int PanelGlyphsDrawn => _panelGlyphs;

    /// <summary>The draw calls the last frame's interface pass issued.</summary>
    internal int UiDrawCalls => _render is { } frame ? frame.Passes[(int)RenderPass.Ui].DrawCalls : 0;

    /// <summary>
    /// The bytes the threads of the pass that are not the frame thread have allocated: the playback's own
    /// thread and the pool its chunks run on, the watch that times its ticks, and the host's loading and glyph
    /// threads. A measurement counts them beside the frame thread's own, because a tick of a replay allocating
    /// nothing is the same promise as a tick of the run it replays
    /// (<c>EngineSuite.CoreLoadReplayScenario</c>).
    /// </summary>
    internal long BytesTheOtherThreadsAllocated =>
        _host.BytesTheLoadingThreadsAllocated + _work.BytesAllocated + _workers.Read();

    /// <summary>The backend, target and window the pass was drawn under, and the playback beside it.</summary>
    internal string MeasuredUnder =>
        DrawnUnder.Line(_host.GpuBackend, _shape.Width, _shape.Height, _host.FramesInFlight)
        + (_shape.VisibleWindow ? ", a visible window" : ", a hidden window")
        + FormattableString.Invariant($", a playback on {_shape.Threads} threads");

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    internal string Produced
    {
        get
        {
            this.WaitForTheJump();
            return FormattableString.Invariant($"the playback jumped to tick {_tickTheJumpReached} of a {_shape.RecordingTicks}-tick core-load recording of {_replayBytes} bytes on {_shape.Threads} threads")
                + FormattableString.Invariant($", {_playbackTicks.TicksTimed} of its ticks timed at a median of {_playbackTicks.AtPercent(50)} ns against the recorded run's {_recordedTicks.AtPercent(50)} ns")
                + FormattableString.Invariant($", while {_framesWhileJumping} of {_shape.MeasuredFrames} measured frames drew the panel in {UiDrawCalls} interface draw calls");
        }
    }

    /// <summary>
    /// What the last frame drew and where the playback stood at it, as one JSON object, or the JSON
    /// <c>null</c> before the first frame (.claude/rules/visibility.md). Built here and nowhere else, so no
    /// measured frame pays for it.
    /// </summary>
    internal string LastFrameJson
    {
        get
        {
            if (_framesRun == 0)
            {
                return "null";
            }

            var playback = _lastPlayback;
            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                writer.WriteNumber("frame", _frame);
                writer.WriteNumber("tick", playback.Tick);
                writer.WriteNumber("lastTick", playback.LastTick);
                writer.WriteNumber("goingTo", playback.GoingTo);
                writer.WriteBoolean("jumping", playback.Jumping);
                writer.WriteNumber("ordersCarried", playback.OrdersCarried);
                writer.WriteString("stopped", playback.Stopped);
                writer.WriteString("failure", playback.Failure);
                writer.WriteNumber("panelQuads", _panelQuads);
                writer.WriteNumber("panelGlyphs", _panelGlyphs);
                writer.WriteNumber("uiDrawCalls", UiDrawCalls);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>
    /// The whole numbers a pass leaves behind: what makes the scene the jump the goal names, and the two tick
    /// medians the tenth is read off (.claude/rules/visibility.md). Read after a pass, never by a frame.
    /// </summary>
    internal IReadOnlyDictionary<string, long> Counts()
    {
        this.WaitForTheJump();
        var playbackMedian = _playbackTicks.AtPercent(50);
        var recordedMedian = _recordedTicks.AtPercent(50);
        // The first three are read off the mechanism and not off the shape the scene was asked for: the ticks
        // the recording the playback opened really holds, the tick the jump the playback carried was really
        // for, and the threads the pool its chunks really ran on. A count read back off the asking would say
        // the same thing whatever the scene did.
        return new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["recordingTicks"] = _scrub.LastTick + 1,
            ["tickJumpedTo"] = _scrub.GoingTo,
            ["threads"] = _jobs.ThreadCount,
            ["tickTheJumpReached"] = _tickTheJumpReached,
            ["ordersCarried"] = _scrub.OrdersCarried,
            ["replayBytes"] = _replayBytes,
            ["framesDrawnWhileJumping"] = _framesWhileJumping,
            ["measuredFrames"] = _shape.MeasuredFrames,
            ["jumpTicksTimed"] = _playbackTicks.TicksTimed,
            ["jumpTicksMissed"] = _playbackTicks.TicksMissed,
            ["playbackTickMedianNanoseconds"] = playbackMedian,
            ["playbackTickPercentile99Nanoseconds"] = _playbackTicks.AtPercent(99),
            ["playbackTickMaximumNanoseconds"] = _playbackTicks.MaximumNanoseconds,
            ["recordedTicksTimed"] = _recordedTicks.Count,
            ["recordedTickMedianNanoseconds"] = recordedMedian,
            ["recordedTickPercentile99Nanoseconds"] = _recordedTicks.AtPercent(99),
            ["recordedTickMaximumNanoseconds"] = _recordedTicks.MaximumNanoseconds,
            ["playbackTickMedianPercentOfTheRecordedRun"] = ShareOf(playbackMedian, recordedMedian),
            ["bytesTheLoadingThreadsAllocatedInTheWindow"] =
                _host.BytesTheLoadingThreadsAllocated - _loadingBytesAtTheJump,
            ["bytesTheGlyphThreadAllocatedInTheWindow"] = _work.BytesAllocated - _glyphBytesAtTheJump,
            ["bytesThePoolAllocatedInTheWindow"] = _workers.Read() - _poolBytesAtTheJump,
            ["bytesTheTickWatchAllocated"] = _playbackTicks.BytesAllocated,
            ["bytesTheFrameThreadAllocatedInTheWindow"] = _frameThreadBytes,
            ["playbackIsHeld"] = this.PlaybackIsHeld ? 1 : 0,
            ["panelQuads"] = _panelQuads,
            ["panelGlyphs"] = _panelGlyphs,
            ["uiDrawCalls"] = UiDrawCalls,
        };
    }

    /// <summary>
    /// What the scene itself failed at, or nothing: the row's own promises, so a miss fails the row rather
    /// than leaving a number for somebody to read off the report. The frame times themselves are the row's
    /// budget and are judged there (<c>PresentationSuite.ReplayScrubScenario</c>).
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        this.WaitForTheJump();
        var faults = new List<string>();
        if (_work.Failure is { } failure)
        {
            faults.Add($"the scene could not carry its glyphs to the GPU: {failure.Message}");
        }

        this.WhatThePlaybackFailedAt(faults);
        this.WhatTheWindowMissed(faults);
        this.WhatTheTickMediansSay(faults);
        return faults;
    }

    // The playback's own account of the jump: a stop short of the tick it was asked for, or a tick it never
    // reached. Either leaves the row's frame times measured beside a jump that was not the one the scene says
    // it measured. A jump its own thread failed is not read here: the wait below rethrows it, so a failure
    // comes out of the pass as the failure it is (ReplayScrub.WaitUntilItStands).
    private void WhatThePlaybackFailedAt(List<string> faults)
    {
        if (_scrub.Stop is { } stop)
        {
            faults.Add(FormattableString.Invariant(
                $"the playback stopped at tick {stop.Tick}: {stop.Reason}"));
        }

        if (_tickTheJumpReached != _shape.TickJumpedTo)
        {
            faults.Add(FormattableString.Invariant(
                $"the jump was for tick {_shape.TickJumpedTo} and the playback stands at {_tickTheJumpReached}"));
        }
    }

    // Whether the window really was the jump's: a frame drawn before the jump was ordered or after it had
    // landed is a frame beside an idle playback, and a pass that timed too few of the playback's ticks has a
    // median of too small a sample to read a tenth off.
    private void WhatTheWindowMissed(List<string> faults)
    {
        if (_framesWhileJumping < _shape.MeasuredFrames)
        {
            faults.Add(FormattableString.Invariant(
                $"{_framesWhileJumping} of the {_shape.MeasuredFrames} measured frames were drawn while the jump ran, where every one of them must be"));
        }

        if (_playbackTicks.TicksTimed < FewestTicksTimed)
        {
            faults.Add(FormattableString.Invariant(
                $"the jump timed {_playbackTicks.TicksTimed} of the playback's ticks, where a median needs at least {FewestTicksTimed}"));
        }
    }

    private void WhatTheTickMediansSay(List<string> faults)
    {
        if (TickMedianFault(_playbackTicks.AtPercent(50), _recordedTicks.AtPercent(50)) is { } fault)
        {
            faults.Add(fault);
        }
    }

    /// <summary>
    /// What the two tick medians of a pass say, or nothing where the playback kept inside the tenth the goal
    /// allows: its median against the median of the run that recorded it, taken in whole nanoseconds times a
    /// whole percent, as the bench's own median limit is (<c>ScenarioJudgement.ReadItsMedianLimit</c>). Both
    /// medians are measured off a wall clock, so the rule is held to its two numbers here and the numbers are
    /// judged by the measured row on a quiet PC (<c>ReplayScrubTickMedianTests</c>).
    /// </summary>
    internal static string? TickMedianFault(long playbackNanoseconds, long recordedNanoseconds) =>
        recordedNanoseconds == 0
            ? "the run that recorded the replay timed no tick, so nothing says whether the playback's "
                + "median is within its tenth"
            : playbackNanoseconds * Percent > recordedNanoseconds * ATenthOverTheRecordedRun
                ? FormattableString.Invariant(
                    $"the playback's tick median of {playbackNanoseconds} ns is over its limit of {ATenthOverTheRecordedRun} % of the recorded run's median of {recordedNanoseconds} ns")
                : null;

    // The jump stood and the watch stopped timing: read once, by whichever reader of the pass comes first.
    // The host is held, so no tick of the playback runs after this and the times are the jump's alone. The
    // wait rethrows whatever the playback's own thread failed the jump with, which is how a failure leaves a
    // pass: nothing a report could say of it would be as plain (ReplayScrub.WaitUntilItStands).
    private void WaitForTheJump()
    {
        if (_jumpHasStood)
        {
            return;
        }

        _jumpHasStood = true;
        _scrub.WaitUntilItStands();
        _playbackTicks.StopTimingTheTicks();
        _tickTheJumpReached = _scrub.Tick;
    }

    private static long ShareOf(long part, long whole) => whole == 0 ? 0 : part * Percent / whole;
}
