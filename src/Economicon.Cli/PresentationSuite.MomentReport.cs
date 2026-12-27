// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The sample drawn while the whole report flow runs through it: the picture captured, the world copied,
    /// the save and the log written in the background, the note typed and submitted, and the bundle closed
    /// (work/report-hotkey/goal.md, <c>Performance</c>).
    /// </summary>
    public const string MomentReportName = $"{Name}:moment-report";

    // The goal states one frame time - no frame over 13.9 ms through capture, note entry and bundle writing -
    // and the 6.9 ms 99th percentile every drawn scene already has at 144 fps (design section 9). The median
    // is held to the same 6.9 ms, as the combined frame's row is: a median above the 99th percentile is
    // impossible, so it never binds where the 99th percentile already does, and nothing here is looser than
    // the goal's own numbers. A budget may be tightened from evidence and never loosened.
    private static readonly TickBudget MomentReportBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    /// <summary>
    /// Whether the report scene draws into the visible window the acceptance asks for
    /// (<c>--visible-window</c>). Hidden by default, because a scene that draws runs offscreen.
    /// </summary>
    public bool VisibleWindow { get; init; }

    private BenchmarkScenario MomentReportScenario() =>
        MomentReportScenarioOf(
            () => MomentReportLoad.Full(VisibleWindow),
            MomentReportLoad.Warmup,
            MomentReportLoad.Measured,
            VisibleWindow);

    /// <summary>The same row over a scene of the caller's, which is how a test runs its wiring.</summary>
    /// <param name="scene">The scene the row measures, made new for each pass.</param>
    /// <param name="warmUpFrames">Frames drawn before the measured ones.</param>
    /// <param name="measuredFrames">Frames whose time and allocation are measured.</param>
    /// <param name="visibleWindow">
    /// Whether that scene presents into a visible window, which decides the clock the row is judged on
    /// (<see cref="BenchmarkScenario.TimedOnTheCpuFrameLessItsWaits"/>).
    /// </param>
    internal BenchmarkScenario MomentReportScenarioOf(
        Func<MomentReportLoad> scene, int warmUpFrames, int measuredFrames, bool visibleWindow)
    {
        MomentReportLoad? load = null;
        return new(
            MomentReportName,
            warmUpFrames,
            measuredFrames,
            MomentReportBudget,
            time =>
            {
                load = StartInterfaceLoad(scene);
                return load.FrameTick(time);
            })
        {
            BeforeEachTick = _ => load!.BeforeTick(),

            // The window goes on past the frames above until both reports have ended: how many frames a
            // capture, a copy of a million-row world and two saves of it take differs by machine, so the
            // count alone cannot promise them.
            MoreMeasuredTicksNeeded = () => load!.TheFlowIsStillRunning,
            MostMeasuredTicks = measuredFrames + MomentReportLoad.MostExtraFrames,
            Produced = () => load?.Produced ?? "no pass",
            Counts = () => load!.Counts(),
            LastTickJson = () => load?.LastFrameJson ?? "null",
            MeasuredUnder = () => load!.MeasuredUnder,
            SavePicture = path => load!.SavePicture(path),
            Faults = () => load!.Faults(),

            // The flow's own frames open a box, type a note into it and click it, and the threads the report
            // is written on - the capture's and the report's - allocate by definition. Their bytes are
            // reported and judged by no rule; the frames with no report collecting are held to no byte at
            // all, which is the row's own promise and is faulted on rather than judged here
            // (MomentReportLoad.Faults).
            MayAllocate = true,
            AllocatedOnOtherThreads = () => MomentReportLoad.BytesEveryOtherThreadAllocated,

            // In a visible window the frames complete one screen refresh apart however little they cost, so
            // the intervals between them measure the display and not the engine: the row is judged on the
            // engine's own CPU frame there, with both waits taken out, and those intervals are reported
            // beside it as the pace the window kept. Drawn hidden there is no display and the intervals are
            // the frame, which is what every other drawn row is judged on
            // (work/moment-report-frame/goal.md, <c>Done when</c>).
            TimedOnTheCpuFrameLessItsWaits = visibleWindow,
        };
    }
}
