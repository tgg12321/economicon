// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The sample screen itself drawn frame after frame while its own simulation runs: ten thousand rows
    /// bound to a publication, the view scrolling a row a frame and re-sorted once a second, a line chart
    /// taking a point a publication, the tabs on screen and the chart's note open
    /// (work/m5-game-ui-tools/goal.md, <c>ui-frame-load</c>).
    /// </summary>
    public const string UiFrameLoadName = $"{Name}:ui-frame-load";

    // The epic's frame for the whole interface: a 99th percentile of the 6.9 ms a game at 144 fps has and no
    // frame over twice it (goal.md of work/m5-acceptance, *Performance*). The shape states no median of its
    // own, and a median above the 99th percentile is impossible, so the median is held to the same 6.9 ms: it
    // never binds where the 99th percentile already does, and nothing here is looser than the epic's own
    // numbers. A budget may be tightened from evidence and never loosened.
    private static readonly TickBudget UiFrameLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario UiFrameLoadScenario() =>
        UiFrameLoadScenarioOf(UiFrameLoad.Full, InterfaceWarmUpFrames, InterfaceMeasuredFrames);

    /// <summary>The same row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario UiFrameLoadScenarioOf(
        Func<UiFrameLoad> scene, int warmUpFrames, int measuredFrames)
    {
        UiFrameLoad? load = null;
        return new(UiFrameLoadName, warmUpFrames, measuredFrames, UiFrameLoadBudget, time =>
        {
            load = StartInterfaceLoad(scene);
            load.Start();
            return load.FrameTick(time);
        })
        {
            Produced = () => load?.Produced ?? "no pass",
            Counts = () => load!.Counts(),
            LastTickJson = () => load?.Report() ?? "null",
            Faults = () => load?.Faults() ?? [],
            MeasuredUnder = () => load!.MeasuredUnder,

            // The screen loads its packs and rasterizes its glyphs on threads of its own while it draws, so
            // those threads allocate by definition and their bytes are reported and judged by no rule. The
            // frame thread is judged all the same, at zero bytes, which is what this row exists to prove
            // (goal.md, *Performance*).
            MayAllocate = true,
            TickThreadMustAllocateNothing = true,
            AllocatedOnOtherThreads = () => load?.BytesTheLoadingThreadsAllocated ?? 0,
        };
    }
}
