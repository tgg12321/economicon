// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The development tools open over the drawn table with one line of their console run on every frame
    /// (work/m5-devtools-console/goal.md, <c>Performance</c>).
    /// </summary>
    public const string DevToolsConsoleName = $"{Name}:devtools-console";

    /// <summary>
    /// The same scene with the tools closed, which the row above is read against: what opening them costs is
    /// the difference between the two medians.
    /// </summary>
    public const string DevToolsConsoleClosedName = $"{Name}:devtools-console-closed";

    // The goal states two frame times for the open row - a 99th percentile of 6.9 ms and no frame over
    // 13.9 ms - and no median, so the median is the 6.9 ms frame every drawn scene has at 144 fps (design
    // section 9), as the tree read's is. Both rows are held to the same times: the closed row draws the same
    // table and is what the open one's added cost is measured against, so a looser budget on it would let a
    // slower table hide an added cost it never had. A budget may be tightened from a measurement and never
    // loosened, and nothing of this scene has been measured yet.
    private static readonly TickBudget DevToolsConsoleBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    // The 0.05 ms the goal allows between the scene with the tools open and the same scene with them closed
    // (work/m5-devtools-console/goal.md, *Performance*, the "Closed" row). The tools' own frame step - laying
    // them out, running the console line and writing their draw list - measured a median of 0.004 ms over
    // 5,000 open frames (work/m5-devtools-console/summary.md), so what is left inside the allowance is the
    // draw of their one extra list.
    private static readonly AddedCostLimit AtMost50MicrosecondsOverTheClosedTools =
        new(DevToolsConsoleClosedName, TimeSpan.FromMilliseconds(0.05));

    private BenchmarkScenario DevToolsConsoleScenario(bool toolsOpen) =>
        DevToolsConsoleScenarioOf(
            toolsOpen,
            () => DevToolsConsoleLoad.Full(
                toolsOpen, TableLoadWarmUpFrames, TableLoadMeasuredFrames, TableLoad.SortEveryFrames),
            TableLoadWarmUpFrames,
            TableLoadMeasuredFrames);

    /// <summary>The same row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario DevToolsConsoleScenarioOf(
        bool toolsOpen, Func<DevToolsConsoleLoad> scene, int warmUpFrames, int measuredFrames)
    {
        DevToolsConsoleLoad? load = null;
        return new(
            toolsOpen ? DevToolsConsoleName : DevToolsConsoleClosedName,
            warmUpFrames,
            measuredFrames,
            DevToolsConsoleBudget,
            time =>
            {
                load = StartInterfaceLoad(scene);
                return load.FrameTick(time);
            })
        {
            BeforeEachTick = _ => load!.BeforeTick(),
            Produced = () => load?.Produced ?? "no pass",

            // Whether the tools were open, the console lines the frames ran and what a frame drew of them,
            // beside the table's own counts (.claude/rules/visibility.md).
            Counts = () => load!.Counts(),
            LastTickJson = () => load?.LastFrameJson ?? "null",
            MeasuredUnder = () => load!.MeasuredUnder,
            Faults = () => load!.Faults(),

            // The host's own art and upload threads and the thread glyphs are carried to the GPU on, held to
            // the same zero as the frame thread: work pushed off the frame is still work the scene does.
            AllocatedOnOtherThreads = () => load?.BytesTheOtherThreadsAllocated ?? 0,
            AddedCostLimit = toolsOpen ? AtMost50MicrosecondsOverTheClosedTools : null,
        };
    }
}
