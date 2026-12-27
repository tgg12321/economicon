// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <content>The same scenario measured under another suite's name, window and budget.</content>
public sealed partial class BenchmarkScenario
{
    /// <summary>
    /// The same scenario measured under another name, over a longer window and against another budget: the
    /// same tick, the same warm-up and the same reporting, with <paramref name="before"/> run before its own
    /// start. An acceptance suite runs the scenes other suites declare over a window and a budget of its
    /// own, and a mod's suite may do the same (work/m4-frame-bench/progress.md, T5). The warm-up is kept
    /// rather than taken, because a scene whose loading, upload or refill lands on a frame counted from its
    /// start would miss its measured window under a longer one.
    /// </summary>
    /// <param name="name">The name to measure it under, <c>pack:name</c>.</param>
    /// <param name="measuredTicks">Ticks whose time and allocation are measured; at least this scenario's.</param>
    /// <param name="budget">What a measured tick may cost under that name.</param>
    /// <param name="before">
    /// Run on the pass's own thread before the scenario starts, for whatever the other suite's pass left
    /// behind: a scene that owns a window or a graphics device cannot stand beside another one.
    /// </param>
    /// <param name="lastTickJson">
    /// What the pass reports about its last tick under this name, where the suite measuring it has something
    /// of its own to say - the load the ticks ran beside, say. None keeps the scenario's own
    /// (<see cref="LastTickJson"/>).
    /// </param>
    /// <param name="faults">
    /// What fails the pass under this name, where the suite measuring it judges something of its own beside
    /// the scenario's. None keeps the scenario's own (<see cref="Faults"/>).
    /// </param>
    /// <param name="measuredUnder">
    /// What the pass was measured under beyond the machine when measured under this name, where the suite
    /// measuring it changes the shape - another window, another queue depth or a load beside it. None keeps
    /// the scenario's own (<see cref="MeasuredUnder"/>).
    /// </param>
    /// <param name="judgedAgainstItsBaseline">
    /// Whether a difference from the baseline stored under this name fails the row, which an acceptance suite
    /// sets for its own rows (<see cref="JudgedAgainstItsBaseline"/>). The scenario's own setting otherwise.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">No measured tick at all.</exception>
    /// <remarks>
    /// A suite may name a shorter window than the scenario's own, because the window is a fact about the
    /// machine the scene was written for and not about the work it does: the same full-size scene measured
    /// over fewer frames is what a machine with no GPU of its own can run in a night
    /// (work/m4-frame-bench/progress.md, T9). A shorter window is a new identity either way, since
    /// <paramref name="measuredUnder"/> names the frames it measured, so no run is read against a baseline of
    /// a longer one.
    /// </remarks>
    public BenchmarkScenario MeasuredAs(
        string name, int measuredTicks, TickBudget budget, Action before,
        Func<string>? lastTickJson = null, Func<IReadOnlyList<string>>? faults = null,
        Func<string>? measuredUnder = null, bool judgedAgainstItsBaseline = false)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(measuredTicks);

        var start = _start;
        return new BenchmarkScenario(
            name,
            WarmUpTicks,
            measuredTicks,
            budget,
            time =>
            {
                before();
                return start(time);
            })
        {
            // Every property the declaring suite set, so what the acceptance reports of a scene is what the
            // scene itself reports. A property added above and not here would be silently dropped from an
            // acceptance row, so a property declared in BenchmarkScenario.cs is copied here in the same
            // commit.
            MoreMeasuredTicksNeeded = MoreMeasuredTicksNeeded,
            MostMeasuredTicks = _mostMeasuredTicks is { } most && most > measuredTicks ? most : measuredTicks,
            BytesAllowedPerTick = _bytesAllowedPerTick,
            Produced = Produced,
            AllocatedOnOtherThreads = AllocatedOnOtherThreads,
            BeforeEachTick = BeforeEachTick,
            ParallelWork = ParallelWork,
            MedianLimit = MedianLimit,
            AddedCostLimit = AddedCostLimit,
            MayAllocate = MayAllocate,
            TickThreadMustAllocateNothing = TickThreadMustAllocateNothing,
            Counts = Counts,
            LastTickJson = lastTickJson ?? LastTickJson,
            Systems = Systems,
            StateHashes = StateHashes,
            Saves = Saves,
            Faults = faults ?? Faults,
            MeasuredUnder = measuredUnder ?? MeasuredUnder,
            JudgedAgainstItsBaseline = judgedAgainstItsBaseline || JudgedAgainstItsBaseline,
            TimesTooSmallToJudgeAgainstABaseline = TimesTooSmallToJudgeAgainstABaseline,
            TimedOnTheCpuFrameLessItsWaits = TimedOnTheCpuFrameLessItsWaits,
            Publications = Publications,
            WritePictures = WritePictures,
            SavePicture = SavePicture,
        };
    }
}
