// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The scene of sixteen series of 100,000 points growing by one each a frame, over a chart of 200 bars
    /// (work/m5-charts/goal.md, <c>Performance</c>).
    /// </summary>
    public const string ChartLoadName = $"{Name}:chart-load";

    // The epic's three times for this scene (work/m5-charts/goal.md, *Performance*). A budget may be tightened
    // from a measurement and never loosened.
    private static readonly TickBudget ChartLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(1),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario ChartLoadScenario() =>
        ChartLoadScenarioOf(ChartLoad.Full, InterfaceWarmUpFrames, InterfaceMeasuredFrames);

    /// <summary>The same row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario ChartLoadScenarioOf(Func<ChartLoad> scene, int warmUpFrames, int measuredFrames)
    {
        ChartLoad? load = null;
        return new(ChartLoadName, warmUpFrames, measuredFrames, ChartLoadBudget, time =>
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
