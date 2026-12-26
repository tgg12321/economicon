// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The scene of 2,000 widgets where every frame answers a typed character and a move of the focus
    /// (work/m5-keyboard-text-entry/goal.md, <c>Performance</c>).
    /// </summary>
    public const string TypingLoadName = $"{Name}:typing-load";

    // The goal states this scene's budget as counts - the character and the focus move in the first frame
    // begun after them, and no byte a frame - which the scene's own faults and the zero-byte rule hold. It
    // states no time, so the row is held to the frame every drawn scene is: 6.9 ms at 144 fps and none over
    // twice it (design section 9), with the median at the 99th percentile's, as frame-load's is.
    private static readonly TickBudget TypingLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario TypingLoadScenario() =>
        TypingLoadScenarioOf(TypingLoad.Full, InterfaceWarmUpFrames, InterfaceMeasuredFrames);

    /// <summary>The same row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario TypingLoadScenarioOf(Func<TypingLoad> scene, int warmUpFrames, int measuredFrames)
    {
        TypingLoad? load = null;
        return new(TypingLoadName, warmUpFrames, measuredFrames, TypingLoadBudget, time =>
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
            Faults = () => load?.Faults() ?? [],
        };
    }
}
