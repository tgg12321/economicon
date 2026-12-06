// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What an earlier good run of one benchmark scenario on one machine cost: the three stored times a later
/// run is judged against (work/m1-measurement/progress.md, T1: each one the median of five runs' own number).
/// </summary>
public sealed record ScenarioBaseline(
    long MedianNanoseconds, long Percentile99Nanoseconds, long MaximumNanoseconds)
{
    /// <summary>
    /// The baseline several runs make: the median of their medians, of their 99th percentiles and of their
    /// maxima, each number taken on its own, so two odd runs of five move none of the others (T1).
    /// </summary>
    internal static ScenarioBaseline MedianOf(List<ScenarioBaseline> runs)
    {
        ArgumentOutOfRangeException.ThrowIfZero(runs.Count, nameof(runs));

        return new ScenarioBaseline(
            MedianOf(runs, static run => run.MedianNanoseconds),
            MedianOf(runs, static run => run.Percentile99Nanoseconds),
            MedianOf(runs, static run => run.MaximumNanoseconds));
    }

    // The median by the rule the measured times are taken with: nearest rank, a number some run really read.
    private static long MedianOf(List<ScenarioBaseline> runs, Func<ScenarioBaseline, long> number)
    {
        var numbers = new long[runs.Count];
        for (var run = 0; run < numbers.Length; run++)
        {
            numbers[run] = number(runs[run]);
        }

        Array.Sort(numbers);
        return ScenarioMeasurement.AtPercent(numbers, 50);
    }
}
