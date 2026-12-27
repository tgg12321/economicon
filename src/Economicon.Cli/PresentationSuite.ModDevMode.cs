// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// A screen running in mod-development mode while an editor saves its layout file, its theme file and its
    /// text file in turn (work/m5-mod-dev-mode/goal.md, <c>Performance</c>).
    /// </summary>
    public const string ModDevModeName = $"{Name}:mod-dev-mode";

    /// <summary>
    /// The same screen with the mode off, which is the row that shows what the mode costs a game that ships
    /// without it: no watcher, no read and no byte a frame.
    /// </summary>
    public const string ModDevModeOffName = $"{Name}:mod-dev-mode-off";

    // The frames a pass may go on for past its count while a save is still on its way. Three saves wait out
    // the watcher's 250 ms quiet window each and are read in the background: a Release pass on the owner's
    // PC took 23,384 frames for the three (progress.md, T4), so this is seven times what has been needed. The
    // pass ends as soon as the third save is drawn, so the bound is only ever reached by a save that never
    // arrives, and the scene's own second-per-save limit is what fails the row then.
    private const int ModDevModeMostExtraFrames = 200_000;

    // The goal states one frame time - no frame over 13.9 ms while the saves land - and no median or 99th
    // percentile, so those are the 6.9 ms frame every drawn scene has at 144 fps (design section 9), as
    // theme-switch's are. Both rows are held to the same times: the row with the mode off draws the same
    // screen, so a looser budget on it would let a slower screen hide what the mode costs.
    private static readonly TickBudget ModDevModeBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario ModDevModeScenario(bool modeIsOn) =>
        ModDevModeScenarioOf(
            modeIsOn,
            () => ModDevModeLoad.Full(modeIsOn, InterfaceWarmUpFrames),
            InterfaceWarmUpFrames,
            InterfaceMeasuredFrames);

    /// <summary>The same row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario ModDevModeScenarioOf(
        bool modeIsOn, Func<ModDevModeLoad> scene, int warmUpFrames, int measuredFrames)
    {
        ModDevModeLoad? load = null;
        return new(
            modeIsOn ? ModDevModeName : ModDevModeOffName,
            warmUpFrames,
            measuredFrames,
            ModDevModeBudget,
            time =>
            {
                load = StartInterfaceLoad(scene);
                return load.FrameTick(time);
            })
        {
            BeforeEachTick = _ => load!.BeforeTick(),
            MoreMeasuredTicksNeeded = () => load!.EditsAreLeft,
            MostMeasuredTicks = measuredFrames + ModDevModeMostExtraFrames,
            Produced = () => load?.Produced ?? "no pass",
            Counts = () => load!.Counts(),
            LastTickJson = () => load?.LastFrameJson ?? "null",
            MeasuredUnder = () => load!.MeasuredUnder,
            SavePicture = path => load!.SavePicture(path),
            Faults = () => load!.Faults(),

            // With the mode on, a read allocates on a thread of its own and the frame that puts a screen
            // built again on view allocates on the frame thread, which is what opening a screen costs and
            // happens once a save rather than once a frame. The scene counts the two kinds of frame apart and
            // faults on the others' first byte (ModDevModeLoad.Faults). With the mode off there is no such
            // frame, so the bench holds the frame thread to no byte at all, which is the row's own promise
            // (work/m5-mod-dev-mode/goal.md, "Off means absent").
            MayAllocate = modeIsOn,
            AllocatedOnOtherThreads = () => load?.BytesTheOtherThreadsAllocated ?? 0,
        };
    }
}
