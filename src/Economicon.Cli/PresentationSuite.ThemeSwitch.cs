// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The drawn table running while the look and the language of its screen are switched
    /// (work/m5-themes-text/goal.md, <c>Performance</c>).
    /// </summary>
    public const string ThemeSwitchName = $"{Name}:theme-switch";

    // Ten switches a pass, each a hundred frames after the one before, over the drawn table's own warm-up: the
    // table takes its sorting buffers at its first sort by a number, which is the second sort.
    private const int ThemeSwitchEveryFrames = 100;

    // The frames a pass may go on for past its count while a switch is still under way. A background load is
    // milliseconds, which on a busy machine is many frames of this scene.
    private const int ThemeSwitchMostExtraFrames = 20_000;

    // The goal states one time: no frame over 13.9 ms during a switch, which the maximum holds over the whole
    // pass. It states no median and no 99th percentile, so those are the 6.9 ms frame every drawn scene has at
    // 144 fps (design section 9), as typing-load's are.
    private static readonly TickBudget ThemeSwitchBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario ThemeSwitchScenario() =>
        ThemeSwitchScenarioOf(
            () => ThemeSwitchLoad.Full(TableLoadWarmUpFrames, InterfaceMeasuredFrames, ThemeSwitchEveryFrames),
            TableLoadWarmUpFrames,
            InterfaceMeasuredFrames);

    /// <summary>The same row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario ThemeSwitchScenarioOf(
        Func<ThemeSwitchLoad> scene, int warmUpFrames, int measuredFrames)
    {
        ThemeSwitchLoad? load = null;
        return new(ThemeSwitchName, warmUpFrames, measuredFrames, ThemeSwitchBudget, time =>
        {
            load = StartInterfaceLoad(scene);
            return load.FrameTick(time);
        })
        {
            BeforeEachTick = _ => load!.BeforeTick(),
            MoreMeasuredTicksNeeded = () => load!.SwitchesAreLeft,
            MostMeasuredTicks = measuredFrames + ThemeSwitchMostExtraFrames,
            Produced = () => load?.Produced ?? "no pass",
            Counts = () => load!.Counts(),
            LastTickJson = () => load?.LastFrameJson ?? "null",
            MeasuredUnder = () => load!.MeasuredUnder,
            SavePicture = path => load!.SavePicture(path),
            Faults = () => load?.Faults() ?? [],

            // A load allocates on its own thread, and the frames that start a switch or put its set in use
            // allocate a little on the frame thread. The goal holds the other frames to no byte, and the bench
            // judges a pass's bytes as one sum, so the scene counts the two kinds of frame apart and faults on
            // the others' first byte (ThemeSwitchLoad.Faults).
            MayAllocate = true,
            AllocatedOnOtherThreads = () => load?.BytesTheOtherThreadsAllocated ?? 0,
        };
    }
}
