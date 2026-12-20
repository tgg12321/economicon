// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;

namespace Economicon.Cli;

// BenchmarkScenario.Start returns a tick delegate. Binding it directly to this pass keeps
// the frame clock local to the scene, including when a byte-count retry builds a new one.
internal sealed class FramePass(Action draw, Func<long> submitted, Func<long> completed, Func<long, TimeSpan> elapsed, Action drain)
{
    private long _first;
    private int _count;

    internal static Action<long> Bind(Action draw, Func<FrameReport> report, Renderer renderer) =>
        new FramePass(
            draw,
            () => report().SubmittedFrame,
            () => report().CompletedFrame,
            renderer.CompletedFrameTime,
            renderer.WaitForSubmittedFrames).Tick;

    internal void Tick(long _) => draw();

    internal void Collect(long[] times, bool final)
    {
        // The first measured submission follows setup and warm-up, some of which may
        // still be in flight. Only retirements at or above this number belong here.
        if (_first == 0)
        {
            _first = submitted();
        }

        if (final)
        {
            drain();
        }

        var latest = completed();
        while (_first + _count <= latest)
        {
            times[_count] = elapsed(_first + _count).Ticks;
            _count++;
        }

        if (final && _count != times.Length)
        {
            throw new InvalidOperationException("The frame pass did not complete every measured tick.");
        }
    }
}
