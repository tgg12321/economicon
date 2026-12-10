// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a scenario's tick cost over the tick of the scenario its <see cref="AddedCostLimit"/> names, measured
/// earlier in the same pass: the difference in the median, the 99th percentile and the maximum, in
/// nanoseconds, and the most its median was allowed to add. Signed, because the slowest of a hundred ticks is
/// the machine as often as it is the work, so the pair can measure the second one faster. The median is the
/// one judged (<see cref="ScenarioJudgement"/>); the other two are information, as the difference from a
/// stored baseline is.
/// </summary>
/// <param name="OverScenario">The <c>pack:name</c> of the scenario the difference is from.</param>
/// <param name="MedianNanoseconds">What this scenario's median cost over that scenario's.</param>
/// <param name="Percentile99Nanoseconds">What its 99th percentile cost over that scenario's.</param>
/// <param name="MaximumNanoseconds">What its slowest tick cost over that scenario's.</param>
/// <param name="AllowedMedianNanoseconds">
/// The most its median was allowed to add: the allowance's own time, or its share of that scenario's median
/// rounded down to whole nanoseconds. The verdict is taken against this number, so a cost exactly at the
/// allowance is exactly at it and not a rounded double.
/// </param>
public sealed record AddedCost(
    string OverScenario,
    long MedianNanoseconds,
    long Percentile99Nanoseconds,
    long MaximumNanoseconds,
    long AllowedMedianNanoseconds)
{
    private const int Whole = 100;

    /// <summary>
    /// What <paramref name="measurement"/> cost over <paramref name="over"/>, the pass of the scenario
    /// <paramref name="limit"/> names, and what <paramref name="limit"/> allowed it.
    /// </summary>
    public static AddedCost Of(AddedCostLimit limit, ScenarioMeasurement measurement, ScenarioMeasurement over)
    {
        ArgumentNullException.ThrowIfNull(limit);
        ArgumentNullException.ThrowIfNull(measurement);
        ArgumentNullException.ThrowIfNull(over);

        return new(
            limit.OfScenario,
            measurement.MedianNanoseconds - over.MedianNanoseconds,
            measurement.Percentile99Nanoseconds - over.Percentile99Nanoseconds,
            measurement.MaximumNanoseconds - over.MaximumNanoseconds,
            AllowedBy(limit, over.MedianNanoseconds));
    }

    /// <summary>
    /// The most <paramref name="limit"/> allows a median to add over a median of
    /// <paramref name="theirMedianNanoseconds"/>: its own time, or its share of that median rounded down.
    /// Rounding down is exact for the verdict, which is this number against the cost: a share taken as whole
    /// nanoseconds times a whole percent fails at the same nanosecond.
    /// </summary>
    internal static long AllowedBy(AddedCostLimit limit, long theirMedianNanoseconds)
    {
        ArgumentNullException.ThrowIfNull(limit);

        // Through 128 bits because a time times a percent can pass 64.
        return limit.AtMostOnItsMedian is { } time
            ? NanosecondsOf(time)
            : (long)((Int128)theirMedianNanoseconds * limit.PercentOfItsMedian / Whole);
    }

    /// <summary>
    /// <paramref name="time"/> in the nanoseconds every time of a report is held in. The limit holds a time
    /// to one whose nanoseconds fit a whole number (<see cref="AddedCostLimit"/>).
    /// </summary>
    internal static long NanosecondsOf(TimeSpan time) => time.Ticks * TimeSpan.NanosecondsPerTick;

    /// <summary>The line the text report prints for it under the scenario whose cost it is.</summary>
    public string LineFor(string scenario) =>
        $"{scenario}: it adds median {MedianNanoseconds} ns, 99th percentile {Percentile99Nanoseconds} ns, "
        + $"maximum {MaximumNanoseconds} ns over {OverScenario}; its median may add "
        + $"{AllowedMedianNanoseconds} ns.";
}
