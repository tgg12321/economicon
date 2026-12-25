// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The name of the scene that measures a frame beside the heaviest world the engine runs: full-size
    /// <c>core-load</c> played through the host's loopback session on eight simulation workers, with a tick
    /// held open and a snapshot taken every hundred ticks (work/m4-frame-bench/goal.md, <c>Heaviest tick</c>).
    /// </summary>
    public const string HeaviestWorldName = $"{Name}:heaviest-world";

    // The epic's budget for every drawn presentation acceptance scene: a 99th percentile of the 6.9 ms frame a
    // game at 144 fps has and no frame over twice it, with the median the host rows already state
    // (goal.md, *Performance*). A budget may be tightened from evidence and never loosened.
    private static readonly TickBudget HeaviestWorldBudget = new(
        Median: TimeSpan.FromMilliseconds(2),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private HeaviestWorldLoad? _heaviestWorld;

    private BenchmarkScenario HeaviestWorldScenario() =>
        new(HeaviestWorldName, HeaviestWorldLoad.Warmup, HeaviestWorldLoad.Measured, HeaviestWorldBudget,
            time =>
            {
                ReleaseTheLatestPass();
                _heaviestWorld = new HeaviestWorldLoad(
                    FramesInFlight, HeaviestWorldLoad.HeavyEveryTicks, HeaviestWorldLoad.HeavyTickLength);
                return _heaviestWorld.Start(time);
            })
        {
            // The window goes on past the frames above until it has held a heavy tick and a snapshot of its
            // own: how many frames those take differs by machine, so the count alone cannot promise them
            // (goal.md, *Heaviest tick*, where 10,000 frames are a floor and not the window).
            MostMeasuredTicks = HeaviestWorldLoad.MostMeasured,
            MoreMeasuredTicksNeeded = () => _heaviestWorld!.MoreFramesNeeded(),
            LastTickJson = () => _heaviestWorld!.Report(),
            Faults = () => _heaviestWorld!.Faults(),

            // An almost empty picture: its median is around 50 microseconds, which moves by a third with how much
            // of the machine the frame thread gets (work/m4-frame-bench/questions.md, Q17).
            TimesTooSmallToJudgeAgainstABaseline = true,

            // As the combined frame's row: the backend, the frame's size and the queue depth decide what a
            // frame costs and none of them is in the name (progress.md, T8).
            MeasuredUnder = () => _heaviestWorld!.MeasuredUnder(),
        };
}
