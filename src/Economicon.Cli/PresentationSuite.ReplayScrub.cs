// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// A jump to tick 9,000 of a 10,000-tick <c>core-load</c> recording, played back on eight threads under a
    /// host with the development tools' scrubber panel open over it
    /// (work/m5-replay-scrubber/goal.md, <c>Performance</c>).
    /// </summary>
    public const string ReplayScrubName = $"{Name}:replay-scrub";

    // The goal states one frame time: no frame over 13.9 ms while the jump re-simulates, which the maximum
    // holds over the whole pass. It states no median and no 99th percentile, so those are the 6.9 ms frame
    // every drawn scene has at 144 fps (design section 9), as the tree read's are. The goal's other limit -
    // the playback's tick median within a tenth of core-load's own - is no frame time at all: the scene times
    // the playback's ticks itself and faults the pass on a median over that tenth
    // (ReplayScrubLoad.Faults). A budget may be tightened from a measurement and never loosened, and nothing
    // of this scene has been measured yet.
    private static readonly TickBudget ReplayScrubBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private BenchmarkScenario ReplayScrubScenario() =>
        ReplayScrubScenarioOf(
            () => ReplayScrubLoad.Full(VisibleWindow), ReplayScrubLoad.Warmup, ReplayScrubLoad.Measured);

    /// <summary>The same row over a scene of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario ReplayScrubScenarioOf(
        Func<ReplayScrubLoad> scene, int warmUpFrames, int measuredFrames)
    {
        ReplayScrubLoad? load = null;
        return new(
            ReplayScrubName,
            warmUpFrames,
            measuredFrames,
            ReplayScrubBudget,
            time =>
            {
                load = StartInterfaceLoad(scene);
                return load.FrameTick(time);
            })
        {
            // The jump is ordered on the first measured frame, where nothing is timed: a developer typing a
            // tick into the panel is the developer's time and not the game's.
            BeforeEachTick = frame => load!.BeforeTick(frame),
            Produced = () => load?.Produced ?? "no pass",
            Counts = () => load!.Counts(),
            LastTickJson = () => load?.LastFrameJson ?? "null",
            MeasuredUnder = () => load!.MeasuredUnder,
            SavePicture = path => load!.SavePicture(path),
            Faults = () => load!.Faults(),

            // The playback's own thread, the pool its chunks run on, the watch that times its ticks and the
            // host's loading and glyph threads, held to the same zero as the frame thread: a tick of a replay
            // allocates nothing, as a tick of the run it replays does
            // (EngineSuite.CoreLoadReplayScenario).
            AllocatedOnOtherThreads = () => load?.BytesTheOtherThreadsAllocated ?? 0,
        };
    }
}
