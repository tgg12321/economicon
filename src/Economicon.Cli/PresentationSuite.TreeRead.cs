// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The screen of widgets drawn while an agent reads its whole widget tree at every frame and drives an
    /// input by widget ID every so many asks (work/m5-ui-control/goal.md, <c>Performance</c>).
    /// </summary>
    public const string TreeReadName = $"{Name}:tree-read";

    // The goal states one frame time: no frame over 13.9 ms while the tree is read, which the maximum holds
    // over the whole pass. It states no median and no 99th percentile, so those are the 6.9 ms frame every
    // drawn scene has at 144 fps (design section 9), as theme-switch's are. The other limit the goal states,
    // 100 ms for an answer of its own, is no frame time at all: the scene times each answer on the agent's
    // thread and faults the pass on one that went past it (TreeReadLoad.Faults).
    private static readonly TickBudget TreeReadBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario TreeReadScenario() =>
        TreeReadScenarioOf(TreeReadLoad.Full, InterfaceWarmUpFrames, InterfaceMeasuredFrames);

    /// <summary>The same row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario TreeReadScenarioOf(
        Func<TimeProvider, TreeReadLoad> scene, int warmUpFrames, int measuredFrames)
    {
        TreeReadLoad? load = null;
        return new(TreeReadName, warmUpFrames, measuredFrames, TreeReadBudget, time =>
        {
            load = StartInterfaceLoad(() => scene(time));
            return load.FrameTick(time);
        })
        {
            BeforeEachTick = _ => load!.BeforeTick(),
            Produced = () => load?.Produced ?? "no pass",
            Counts = () => load!.Counts(),
            LastTickJson = () => load?.LastFrameJson ?? "null",
            MeasuredUnder = () => load!.MeasuredUnder,
            Faults = () => load!.Faults(),

            // The frame thread allocates nothing, and neither does the agent's: a warmed answer reuses the
            // copy of the screen and the writer behind it (Economicon.UI.Tests.ScreenReadsAllocationTests),
            // so the agent's bytes are counted here beside the scene's upload and glyph threads and held to
            // the same zero.
            AllocatedOnOtherThreads = () => load?.BytesTheOtherThreadsAllocated ?? 0,
        };
    }
}
