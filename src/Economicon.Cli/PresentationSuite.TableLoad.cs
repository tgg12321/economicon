// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The drawn table: 10,000 rows by 8 columns of real glyphs, a thousand rows changing and the view
    /// scrolling a row every frame, sorted again once a second (work/m5-layout-tree/goal.md,
    /// <c>Performance</c>). The engine suite's <c>engine:table-load</c> is the same table's CPU work alone,
    /// and the names differ past the pack because the acceptance suite tells its rows apart without it.
    /// </summary>
    public const string TableLoadName = $"{Name}:drawn-table-load";

    // Two sorts' worth of warm-up, as engine:table-load has, and the 10,000 frames the goal asks for.
    private const int TableLoadWarmUpFrames = 2 * TableLoad.SortEveryFrames;
    private const int TableLoadMeasuredFrames = 10_000;

    // The epic's three times for this scene (work/m5-layout-tree/goal.md, *Performance*). A budget may be
    // tightened from a measurement and never loosened.
    private static readonly TickBudget TableLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(2),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario TableLoadScenario() =>
        TableLoadScenarioOf(
            () => DrawnTableLoad.Full(TableLoadWarmUpFrames, TableLoadMeasuredFrames, TableLoad.SortEveryFrames),
            TableLoadWarmUpFrames,
            TableLoadMeasuredFrames);

    /// <summary>The same row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario TableLoadScenarioOf(Func<DrawnTableLoad> scene, int warmUpFrames, int measuredFrames)
    {
        DrawnTableLoad? load = null;
        return new(TableLoadName, warmUpFrames, measuredFrames, TableLoadBudget, time =>
        {
            load = StartInterfaceLoad(scene);
            return load.FrameTick(time);
        })
        {
            BeforeEachTick = _ => load!.BeforeTick(),
            Produced = () => load?.Produced ?? "no pass",

            // The rows the area shows beside the most a frame laid out, and a sorting frame's own work beside
            // the other frames' (work/m5-layout-tree/goal.md, *Performance*).
            Counts = () => load!.Counts(),
            LastTickJson = () => load?.LastFrameJson ?? "null",
            AllocatedOnOtherThreads = () => load?.BytesTheOtherThreadsAllocated ?? 0,
            MeasuredUnder = () => load!.MeasuredUnder,
        };
    }
}
