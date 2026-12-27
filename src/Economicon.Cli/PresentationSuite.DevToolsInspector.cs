// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The development tools' inspector paging a million-row store, their thirty-two plots and their
    /// profiler view of a two-hundred-system world, over the drawn table with its heaviest tick
    /// (work/m5-inspector-profiler/goal.md, <c>Performance</c>).
    /// </summary>
    public const string DevToolsInspectorName = $"{Name}:devtools-inspector";

    // The goal states two frame times for this scene - a 99th percentile of 6.9 ms and no frame over 13.9 ms -
    // and no median, so the median is the 6.9 ms frame every drawn scene has at 144 fps (design section 9), as
    // the console row's is. A budget may be tightened from a measurement and never loosened, and nothing of
    // this scene has been measured yet.
    private static readonly TickBudget DevToolsInspectorBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario DevToolsInspectorScenario() =>
        DevToolsInspectorScenarioOf(
            () => DevToolsInspectorLoad.Full(
                TableLoadWarmUpFrames, TableLoadMeasuredFrames, TableLoad.SortEveryFrames),
            TableLoadWarmUpFrames,
            TableLoadMeasuredFrames);

    /// <summary>The same row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario DevToolsInspectorScenarioOf(
        Func<DevToolsInspectorLoad> scene, int warmUpFrames, int measuredFrames)
    {
        DevToolsInspectorLoad? load = null;
        return new(
            DevToolsInspectorName,
            warmUpFrames,
            measuredFrames,
            DevToolsInspectorBudget,
            time =>
            {
                load = StartInterfaceLoad(scene);
                return load.FrameTick(time);
            })
        {
            BeforeEachTick = _ => load!.BeforeTick(),
            Produced = () => load?.Produced ?? "no pass",

            // The store's rows, the rows a page shows, the plots drawing and the systems the profiler reads,
            // beside the table's own counts and the two readings of what a metric series costs
            // (.claude/rules/visibility.md).
            Counts = () => load!.Counts(),
            LastTickJson = () => load?.LastFrameJson ?? "null",
            MeasuredUnder = () => load!.MeasuredUnder,
            Faults = () => load!.Faults(),

            // The host's own art and upload threads and the thread glyphs are carried to the GPU on: work
            // pushed off the frame is still work the scene does.
            AllocatedOnOtherThreads = () => load?.BytesTheOtherThreadsAllocated ?? 0,

            // The frame reads a state answer with a JSON document whenever the inspector's or the profiler's
            // own query is answered, which is work a developer's click pays for and which the engine's tools
            // have always done (Inspector.ReadWhatTheRunAnswered). The goal's budget for this scene is its
            // frame times; the bytes are reported beside them so the quiet-window run records what paging
            // costs rather than leaving it to be guessed.
            MayAllocate = true,
        };
    }
}
