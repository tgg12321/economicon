// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>The frame that takes a publication of 10,000 rows by 8 columns and binds a table to it.</summary>
    public const string BindLoadName = $"{Name}:bind-load";

    /// <summary>The tick that publishes those rows, whose budget is what it adds over the row below.</summary>
    public const string BindLoadTickName = $"{Name}:bind-load-tick";

    /// <summary>The same ticks with nobody watching, which the publishing tick is read against.</summary>
    public const string BindLoadTickNoViewName = $"{Name}:bind-load-tick-no-view";

    // Frames wait for a tick each, so a pass is about 27 seconds at 40 ticks a second. The ticks run as fast
    // as they can.
    private const int BindLoadWarmUp = 60;
    private const int BindLoadMeasured = 1_001;

    // The goal's two medians of 0.5 ms (work/m5-data-binding/goal.md, *Performance*): what a frame that takes a
    // publication costs, and what publishing adds to a tick. It states no other time, so the frame's 99th
    // percentile and maximum are the ones every drawn frame has (design section 9) and the whole tick has the
    // ceiling publish-load's has. A budget may be tightened from a measurement and never loosened.
    private static readonly TickBudget BindLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(0.5),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private static readonly TickBudget BindLoadTickBudget = new(
        Median: TimeSpan.FromMilliseconds(4),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private static readonly AddedCostLimit AtMostHalfAMillisecondOverTheUnwatchedTick =
        new(BindLoadTickNoViewName, TimeSpan.FromMilliseconds(0.5));

    private BenchmarkScenario BindLoadScenario() =>
        BindLoadScenarioOf(
            () => new BindLoad(
                BindLoadModule.ScenarioRows, BindLoadModule.ScenarioChangedPerTick, BindLoad.SceneRate,
                BindLoad.SceneWidth, BindLoad.SceneHeight),
            BindLoadWarmUp,
            BindLoadMeasured);

    /// <summary>The frame row over a scene and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario BindLoadScenarioOf(Func<BindLoad> scene, int warmUpFrames, int measuredFrames)
    {
        BindLoad? load = null;
        return new(BindLoadName, warmUpFrames, measuredFrames, BindLoadBudget, _ =>
        {
            load = StartInterfaceLoad(scene);
            load.Start();

            // On the host clock and not on the intervals between completions: those would hold the wait for the
            // tick, where this holds the engine's own part of the frame alone, from its start to the picture
            // being handed to the graphics card. The card's part is left out of this row and of no other (the
            // owner, 2026-12-25; work/m5-data-binding/questions.md).
            return _ => load.FrameThatTakesAPublication();
        })
        {
            BeforeEachTick = _ => load!.WaitForAPublication(),
            Produced = () => load?.Produced ?? "no pass",
            LastTickJson = () => load?.Report() ?? "null",
            Faults = () => load?.Faults() ?? [],
            MeasuredUnder = () => load!.MeasuredUnder,
        };
    }

    private BenchmarkScenario BindLoadTickScenario(bool watched) =>
        BindLoadTickScenarioOf(
            BindLoadModule.ScenarioRows, BindLoadModule.ScenarioChangedPerTick, watched, BindLoadWarmUp,
            BindLoadMeasured);

    /// <summary>A tick row over a world and a window of the caller's, which is how a test runs its wiring.</summary>
    internal BenchmarkScenario BindLoadTickScenarioOf(
        int rows, int changedPerTick, bool watched, int warmUpTicks, int measuredTicks)
    {
        BindLoadTicks? load = null;
        return new(
            watched ? BindLoadTickName : BindLoadTickNoViewName, warmUpTicks, measuredTicks, BindLoadTickBudget, _ =>
            {
                load = StartInterfaceLoad(() => new BindLoadTicks(rows, changedPerTick, watched));
                return _ => load.RunTick();
            })
        {
            BeforeEachTick = _ => load!.TakeThePublication(),
            Produced = () => load?.Produced ?? "no pass",
            Faults = () => load?.Faults() ?? [],
            AddedCostLimit = watched ? AtMostHalfAMillisecondOverTheUnwatchedTick : null,
        };
    }
}
