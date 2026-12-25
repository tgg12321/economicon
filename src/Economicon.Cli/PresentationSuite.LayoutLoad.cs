// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The layout and draw list of a screen of 5,000 nested widgets, one widget's text changing every frame
    /// (work/m5-layout-tree/goal.md, <c>Performance</c>).
    /// </summary>
    public const string LayoutLoadName = $"{Name}:layout-load";

    /// <summary>The same screen's whole frames, among them the ones a scale change lays out from nothing.</summary>
    public const string LayoutLoadFrameName = $"{Name}:layout-load-frame";

    // How often the display's scale changes: ten full layouts over the measured frames, few enough that the
    // median and the 99th percentile are of frames where one text changed.
    private const int LayoutLoadScaleEveryFrames = 100;

    // The goal states two times on two clocks, so the scene has two rows. Layout plus draw list is CPU work
    // inside the frame, a median of 0.3 ms, timed on the host clock. "No frame over 13.9 ms for the full
    // re-layout" is about the drawn frame, timed as every drawn frame is. Neither row has a 99th percentile
    // of its own in the goal, and the second no median, so each is held to the one limit the goal gives.
    private static readonly TickBudget LayoutLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(0.3),
        Percentile99: TimeSpan.FromMilliseconds(13.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private static readonly TickBudget LayoutLoadFrameBudget = new(
        Median: TimeSpan.FromMilliseconds(13.9),
        Percentile99: TimeSpan.FromMilliseconds(13.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario LayoutLoadScenario() =>
        LayoutLoadScenarioOf(
            () => LayoutLoad.Full(LayoutLoadScaleEveryFrames), InterfaceWarmUpFrames, InterfaceMeasuredFrames);

    private BenchmarkScenario LayoutLoadFrameScenario() =>
        LayoutLoadFrameScenarioOf(
            () => LayoutLoad.Full(LayoutLoadScaleEveryFrames), InterfaceWarmUpFrames, InterfaceMeasuredFrames);

    /// <summary>The layout row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario LayoutLoadScenarioOf(Func<LayoutLoad> scene, int warmUpFrames, int measuredFrames) =>
        LayoutLoadRow(LayoutLoadName, LayoutLoadBudget, scene, warmUpFrames, measuredFrames, layoutAlone: true);

    /// <summary>The frame row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario LayoutLoadFrameScenarioOf(
        Func<LayoutLoad> scene, int warmUpFrames, int measuredFrames) =>
        LayoutLoadRow(
            LayoutLoadFrameName, LayoutLoadFrameBudget, scene, warmUpFrames, measuredFrames, layoutAlone: false);

    private BenchmarkScenario LayoutLoadRow(
        string name, TickBudget budget, Func<LayoutLoad> scene, int warmUpFrames, int measuredFrames,
        bool layoutAlone)
    {
        LayoutLoad? load = null;
        return new(name, warmUpFrames, measuredFrames, budget, time =>
        {
            load = StartInterfaceLoad(scene);
            return layoutAlone ? _ => load.LayOutTheFrame() : load.FrameTick(time);
        })
        {
            BeforeEachTick = _ =>
            {
                // The layout row draws each frame it timed the layout of between ticks, before the screen
                // changes again, so its layouts run between real frames and the drawing is not in their time.
                if (layoutAlone)
                {
                    load!.DrawTheFrame();
                }

                load!.BeforeTick();
            },
            Produced = () => load?.Produced ?? "no pass",
            LastTickJson = () => load?.LastFrameJson ?? "null",
            AllocatedOnOtherThreads = () => load?.BytesTheOtherThreadsAllocated ?? 0,
            MeasuredUnder = () => load!.MeasuredUnder,
        };
    }
}
