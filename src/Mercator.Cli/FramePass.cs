// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Render;

namespace Mercator.Cli;

// BenchmarkScenario.Start returns a tick delegate. Binding it directly to this pass keeps
// the frame clock local to the scene, including when a byte-count retry builds a new one.
internal sealed class FramePass(
    Action draw,
    Func<FrameEvidence> submission,
    Func<long> completed,
    Func<long, TimeSpan> elapsed,
    Action drain,
    TimeProvider time)
{
    // What the whole CPU frame is recorded under: everything a frame does, the host's own stages among them
    // (Mercator.Host.FrameZones), falls inside this one zone.
    private const string FrameZone = "frame";

    // SDL allows between one and three frames pending on the GPU and defaults to two
    // (RendererSettings.FramesInFlight; wiki.libsdl.org/SDL3/SDL_SetGPUAllowedFramesInFlight), and the
    // renderer retires a submission before more than that many newer ones exist, so one slot more than the
    // most it allows holds every submission from the frame that made it until its own completion has been
    // consumed. A completion whose slot a newer frame has taken faults rather than reporting that frame's
    // numbers (progress.md, T1).
    private readonly FrameEvidence[] _inFlight = new FrameEvidence[RendererSettings.MostFramesInFlight + 1];
    private long _submitted;
    private long _first;
    private int _count;
    private FrameHitches? _hitches;
    private long[]? _gpuIntervals;

    // The pass itself and not only its tick: a scene opens its own zones in the pass's profiler, as a scene
    // with a host of its own hands that profiler to the host (FrameLoad.Setup).
    internal static FramePass Bind(Action draw, Func<FrameReport> report, Renderer renderer, TimeProvider time) =>
        new(
            draw,
            // A scene with no session of its own shows no publication tick; the renderer's report holds the rest.
            () => FrameEvidence.Of(report(), shownTick: null),
            () => report().CompletedFrame,
            renderer.CompletedFrameTime,
            renderer.WaitForSubmittedFrames,
            time);

    /// <summary>
    /// The measured frame whose GPU-inclusive interval was the longest, as that frame itself was submitted:
    /// what it drew, the tick it showed and what it cost on the CPU. Zero before any completion.
    /// </summary>
    internal FrameEvidence Slowest { get; private set; }

    /// <summary>The interval <see cref="Slowest"/> took, which the frame's own CPU time is a part of.</summary>
    internal TimeSpan SlowestFrameTime { get; private set; }

    /// <summary>Measured completions consumed, each exactly once and in order.</summary>
    internal int Completions => _count;

    /// <summary>
    /// How much of the measured frames was the wait for a frame in flight: the GPU time inside those CPU
    /// frames, which the judged statistics take out frame by frame
    /// (<see cref="FrameEvidence.CpuFrameLessItsWaits"/>). Zero on a pass whose frames never found the queue
    /// full, so a scene's report says whether a wait was there to take out at all.
    /// </summary>
    internal TimeSpan WaitedForFramesInFlight { get; private set; }

    /// <summary>
    /// How much of the measured frames was the wait for the window's next image: the display's own pacing
    /// inside those CPU frames, which the judged statistics take out frame by frame beside the GPU's wait.
    /// Zero on a pass drawing into an offscreen target, which has no display to wait for, so a scene's report
    /// says how much of its window the screen's refresh was.
    /// </summary>
    internal TimeSpan WaitedForTheWindowsNextImage { get; private set; }

    /// <summary>
    /// Times the measured frames on the CPU frame from its start to its submission, less the waits the GPU
    /// and the display put in it, and records the GPU-inclusive interval of each of them into
    /// <paramref name="gpuIntervals"/> instead. The policy a nightly run on a hosted software driver is
    /// measured under, where the interval between completions is the driver's speed and not the engine's
    /// (work/m4-frame-bench/goal.md, nightly CPU statistics), and the policy a scene drawing into a visible
    /// window declares for itself, where that interval is the screen's refresh rate
    /// (<see cref="BenchmarkScenario.TimedOnTheCpuFrameLessItsWaits"/>). Called before the warm-up, with room
    /// for every frame the pass may measure, so no frame of the pass allocates.
    /// </summary>
    internal void TimeTheCpuFrame(long[] gpuIntervals)
    {
        ArgumentNullException.ThrowIfNull(gpuIntervals);

        _gpuIntervals = gpuIntervals;
    }

    /// <summary>
    /// The frame thread's profiler, which the pass opens <see cref="FrameZone"/> in around every frame: a
    /// scene hands it to its host, and whatever a view of that host opens is recorded inside that zone
    /// (<see cref="Mercator.Host.GameHost.Profiler"/>). It records nothing until the pass is asked to
    /// capture hitches, and a zone opened while it records nothing reads no clock.
    /// </summary>
    internal Profiler Zones { get; } = new(time, FrameHitches.ZonesAFrame);

    /// <summary>
    /// The frames of the pass that went over the threshold, with their zones; none until the pass has been
    /// asked to capture them.
    /// </summary>
    internal FrameHitches? Hitches => _hitches;

    /// <summary>
    /// Keeps the CPU zones of every completed frame longer than <paramref name="threshold"/>, and switches
    /// the frame thread's zones on. Called before the warm-up, so every measured frame is capturable.
    /// </summary>
    internal void CaptureHitchesOver(TimeSpan threshold)
    {
        _hitches = new FrameHitches(Zones, threshold);
        Zones.Capturing = true;
    }

    internal void Tick(long _)
    {
        var started = time.GetTimestamp();
        using (Zones.OpenZone(FrameZone))
        {
            draw();
        }

        // The whole CPU frame and not the renderer's part of it: the event pump, the input state, the
        // published rows a view reads and whatever a scene moves before IRenderer.BeginFrame are CPU work the
        // frame pays for, and FrameReport.CpuTimeToSubmit covers none of it (goal.md, *Done when*, timing and
        // allocation accounting). Both go on the evidence, separately, and neither stands for the interval the
        // GPU-inclusive frame time measures.
        var cpuFrameTime = time.GetElapsedTime(started);
        var frame = submission() with { CpuFrameTime = cpuFrameTime };

        _submitted = frame.SubmittedFrame;
        _inFlight[(int)(_submitted % _inFlight.Length)] = frame;
        _hitches?.Submitted(_submitted, started);
    }

    internal void Collect(long[] times, int submitted, bool final)
    {
        // The first measured submission follows setup and warm-up, some of which may
        // still be in flight. Only retirements at or above this number belong here.
        if (_first == 0)
        {
            _first = _submitted;
        }

        if (final)
        {
            drain();
        }

        var latest = completed();
        while (_first + _count <= latest)
        {
            var frame = _first + _count;
            var interval = elapsed(frame);
            var evidence = TheEvidenceOf(frame, interval);

            times[_count] = TimeOf(evidence, interval);
            WaitedForFramesInFlight += evidence.WaitedForAFrameInFlight;
            WaitedForTheWindowsNextImage += evidence.WaitedForTheWindowsNextImage;

            _hitches?.Completed(frame, evidence, interval, latest);
            if (interval > SlowestFrameTime)
            {
                SlowestFrameTime = interval;
                Slowest = evidence;
            }

            _count++;
        }

        if (final && _count != submitted)
        {
            throw new InvalidOperationException("The frame pass did not complete every measured tick.");
        }
    }

    // The frame's own record, as it was submitted, or a fault naming what went wrong instead: a completion
    // whose slot a newer submission has taken, and a frame the renderer never stamped, which would read as no
    // time at all and enter the statistics as the fastest frame of the pass.
    private FrameEvidence TheEvidenceOf(long frame, TimeSpan interval)
    {
        var evidence = _inFlight[(int)(frame % _inFlight.Length)];
        if (evidence.SubmittedFrame != frame)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"Measured frame {frame} completed after frame {evidence.SubmittedFrame} had taken its record."));
        }

        if (interval <= TimeSpan.Zero)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"Measured frame {frame} completed with no interval of its own."));
        }

        return evidence;
    }

    // The clock this pass is timed on: the GPU-inclusive interval between this frame's completion and the
    // one before it, or, where the CPU frame was asked for, the engine's own frame with the interval kept
    // beside it for the report (TimeTheCpuFrame).
    private long TimeOf(FrameEvidence evidence, TimeSpan interval)
    {
        if (_gpuIntervals is not { } gpu)
        {
            return interval.Ticks;
        }

        gpu[_count] = interval.Ticks;
        return evidence.CpuFrameLessItsWaits.Ticks;
    }
}
