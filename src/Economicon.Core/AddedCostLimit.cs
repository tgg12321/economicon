// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// What a <see cref="BenchmarkScenario"/> may cost over the scenario named <paramref name="OfScenario"/>,
/// measured earlier in the same pass. The allowance comes in two forms. A share of that scenario's median
/// (<paramref name="PercentOfItsMedian"/>) is how a scenario says "this is the same work with the
/// diagnostics switched on, and switching them on may cost a fifth of the tick": two medians of one pass on
/// one machine, so the allowance holds or fails whatever the machine's speed. A time
/// (<see cref="AtMostOnItsMedian"/>) is how it says a budget that is a promise about the frame rather than
/// about the other scenario - "a thousand commands a tick add at most a millisecond" - which is the same
/// number of nanoseconds on a fast machine and a slow one. Only the median is judged - the 99th percentile
/// of a difference swung from -1.2 to +7.4 ms over quiet passes of the engine's own pair, so an allowance on
/// it would fail runs that are only the machine (work/m1-jobs/questions.md, Q1).
/// </summary>
/// <param name="OfScenario">The <c>pack:name</c> of the scenario this one's cost is read against.</param>
/// <param name="PercentOfItsMedian">
/// The most this scenario's median may add to that median, in whole percent of it. Zero for an allowance
/// that is a time, which is not read as a share of anything.
/// </param>
public sealed record AddedCostLimit(string OfScenario, int PercentOfItsMedian)
{
    // The longest allowance a time may be: past this its nanoseconds do not fit the whole numbers every time
    // in a report is held in (ScenarioMeasurement), and no tick of a benchmark is anywhere near it.
    private static readonly TimeSpan MostATimeMayBe =
        TimeSpan.FromTicks(long.MaxValue / TimeSpan.NanosecondsPerTick);

    /// <summary>
    /// An allowance of <paramref name="atMostOnItsMedian"/> over the median of
    /// <paramref name="ofScenario"/>, whatever that median is: the form a budget takes when it is a promise
    /// about the frame.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A negative time, which no median can add, or one whose nanoseconds do not fit a whole number.
    /// </exception>
    public AddedCostLimit(string ofScenario, TimeSpan atMostOnItsMedian)
        : this(ofScenario, PercentOfItsMedian: 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(atMostOnItsMedian, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(atMostOnItsMedian, MostATimeMayBe);
        AtMostOnItsMedian = atMostOnItsMedian;
    }

    /// <summary>
    /// The time this scenario's median may add over that median, for an allowance said as a time; none for
    /// one said as a share of it, which is <see cref="PercentOfItsMedian"/>.
    /// </summary>
    public TimeSpan? AtMostOnItsMedian { get; }

    /// <summary>
    /// The most this scenario's 99th percentile may add to that scenario's, in whole percent of it. Zero,
    /// the default, leaves the 99th percentile reported and judged by nothing, which is what an allowance
    /// over work of a different shape has to do: the 99th percentile of such a difference swung from -1.2 to
    /// +7.4 ms over quiet passes of the engine's own diagnostics pair (work/m1-jobs/questions.md, Q1). A
    /// scenario sets it where the two passes are the same work measured over the same ticks, and the share
    /// is then the tolerance a run of it is read against from one build to the next.
    /// </summary>
    public int PercentOfItsPercentile99 { get; init; }
}
