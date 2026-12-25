// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The scene of 2,000 widgets of every kind, with the pointer hovering another one every frame and a
    /// tooltip opening every thirty (work/m5-widgets/goal.md, <c>Performance</c>).
    /// </summary>
    public const string WidgetsLoadName = $"{Name}:widgets-load";

    // The epic's three times for this scene (work/m5-widgets/goal.md, *Performance*). A budget may be tightened
    // from a measurement and never loosened.
    private static readonly TickBudget WidgetsLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(1),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario WidgetsLoadScenario() =>
        WidgetsLoadScenarioOf(WidgetsLoad.Full, InterfaceWarmUpFrames, InterfaceMeasuredFrames);

    /// <summary>The same row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario WidgetsLoadScenarioOf(Func<WidgetsLoad> scene, int warmUpFrames, int measuredFrames)
    {
        WidgetsLoad? load = null;
        return new(WidgetsLoadName, warmUpFrames, measuredFrames, WidgetsLoadBudget, time =>
        {
            load = StartInterfaceLoad(scene);
            return load.FrameTick(time);
        })
        {
            BeforeEachTick = _ => load!.BeforeTick(),
            Produced = () => load?.Produced ?? "no pass",
            LastTickJson = () => load?.LastFrameJson ?? "null",
            AllocatedOnOtherThreads = () => load?.BytesTheOtherThreadsAllocated ?? 0,
            MeasuredUnder = () => load!.MeasuredUnder,
        };
    }
}
