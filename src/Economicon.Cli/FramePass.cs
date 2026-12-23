// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;

namespace Economicon.Cli;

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

    internal static Action<long> Bind(Action draw, Func<FrameReport> report, Renderer renderer, TimeProvider time) =>
        new FramePass(
            draw,
            () => EvidenceOf(report()),
            () => report().CompletedFrame,
            renderer.CompletedFrameTime,
            renderer.WaitForSubmittedFrames,
            time).Tick;

    /// <summary>
    /// The measured frame whose GPU-inclusive interval was the longest, as that frame itself was submitted:
    /// what it drew, the tick it showed and what it cost on the CPU. Zero before any completion.
    /// </summary>
    internal FrameEvidence Slowest { get; private set; }

    /// <summary>The interval <see cref="Slowest"/> took, which the frame's own CPU time is a part of.</summary>
    internal TimeSpan SlowestFrameTime { get; private set; }

    /// <summary>Measured completions consumed, each exactly once and in order.</summary>
    internal int Completions => _count;

    internal void Tick(long _)
    {
        var started = time.GetTimestamp();
        draw();

        // The whole CPU frame and not the renderer's part of it: the event pump, the input state, the
        // published rows a view reads and whatever a scene moves before IRenderer.BeginFrame are CPU work the
        // frame pays for, and FrameReport.CpuTimeToSubmit covers none of it (goal.md, *Done when*, timing and
        // allocation accounting). Both go on the evidence, separately, and neither stands for the interval the
        // GPU-inclusive frame time measures.
        var cpuFrameTime = time.GetElapsedTime(started);
        var frame = submission() with { CpuFrameTime = cpuFrameTime };
        _submitted = frame.SubmittedFrame;
        _inFlight[(int)(_submitted % _inFlight.Length)] = frame;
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
            var evidence = _inFlight[(int)(frame % _inFlight.Length)];
            if (evidence.SubmittedFrame != frame)
            {
                throw new InvalidOperationException(FormattableString.Invariant(
                    $"Measured frame {frame} completed after frame {evidence.SubmittedFrame} had taken its record."));
            }

            // A frame the renderer never stamped reads as no time at all, and would enter the statistics as
            // the fastest frame of the pass.
            if (interval <= TimeSpan.Zero)
            {
                throw new InvalidOperationException(FormattableString.Invariant(
                    $"Measured frame {frame} completed with no interval of its own."));
            }

            times[_count] = interval.Ticks;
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

    // A scene with no session of its own shows no publication tick; the renderer's report holds the rest.
    private static FrameEvidence EvidenceOf(FrameReport report) => new(
        report.SubmittedFrame,
        ShownTick: null,
        report.CpuTimeToSubmit,
        CpuFrameTime: default,
        report.DrawCalls,
        report.SpritesDrawn,
        report.MeshInstancesDrawn);
}
