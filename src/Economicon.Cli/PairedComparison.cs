// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What runs of two builds, paired and measured alternately, say about one scenario: the median of the pairs'
/// ratios new/old, a two-sided interval for that median taken from the order statistics of the pairs, and
/// whether that interval puts the new code more than <see cref="TolerancePercent"/> over the base build.
/// Nothing here assumes the ratio has a distribution, because under co-tenancy it has two: a run's median
/// lands on one of two levels about 18 % apart (work/bench-ab/progress.md, T1).
/// </summary>
public sealed record PairedComparison(
    MeasuredPair MedianRatio,
    MeasuredPair LowerBound,
    MeasuredPair UpperBound,
    int CoveragePerMille,
    int Pairs)
{
    /// <summary>
    /// How much slower than the base build the new code may read and still pass: nearly six times the 0.87 %
    /// the noise floor's own interval reaches on a quiet PC, about a quarter of the 19.4 % slowdown T1
    /// planted, and inside the untouched gap between the two measured distributions. Loosening it is the
    /// owner's (goal.md, *Owner decides*).
    /// </summary>
    public const int TolerancePercent = 5;

    /// <summary>
    /// The fewest pairs this interval can be had from at <see cref="ConfidencePercent"/>: at five or fewer no
    /// pair of order statistics covers the median that often, so a comparison that answered anyway would
    /// never fail however slow the new code was.
    /// </summary>
    public const int LeastPairs = 6;

    /// <summary>
    /// The most pairs a comparison takes. Two runs a pair at about a second each, so 64 pairs is already
    /// over two minutes of measurement, and the exact binomial arithmetic below stays far inside 128 bits.
    /// </summary>
    public const int MostPairs = 64;

    // How often the interval is to cover the true median. 95 % is what the two sources this was chosen
    // against report at (dotnet/performance's ResultsComparer and Burke 2016; work/bench-ab/progress.md, T2).
    // LeastPairs is the smallest number of pairs that reaches it and moves with it.
    private const int ConfidencePercent = 95;

    /// <summary>The name of the test a comparison uses, for a report to print beside its numbers.</summary>
    public const string Test = "median pair ratio, distribution-free interval from order statistics";

    /// <summary>
    /// Whether the new code is clear of the tolerance: it fails only when the whole interval lies above the
    /// tolerance, so load that hits one build harder than the other widens the interval instead of failing
    /// the run (T1: 0 of 720,000 resampled draws of equal code failed this rule).
    /// </summary>
    public bool Passes => !LowerBound.IsSlowerByMoreThan(TolerancePercent);

    /// <summary>
    /// Judges <paramref name="pairs"/> measured medians of the same scenario, each pair one run of each
    /// build. Order matters to none of it, so a caller may hand them over as they were measured.
    /// </summary>
    public static PairedComparison Of(IReadOnlyList<MeasuredPair> pairs)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        if (pairs.Count < LeastPairs)
        {
            throw new ArgumentException(
                $"A comparison needs at least {LeastPairs} pairs for an interval at {ConfidencePercent} %, "
                + $"and was given {pairs.Count}.",
                nameof(pairs));
        }

        if (pairs.Count > MostPairs)
        {
            throw new ArgumentException(
                $"A comparison takes at most {MostPairs} pairs, and was given {pairs.Count}.", nameof(pairs));
        }

        var sorted = Sorted(pairs);
        var (rank, coveragePerMille) = BoundOf(sorted.Length);
        return new PairedComparison(
            // The median by nearest rank, the rule every percentile in a report is taken by
            // (ScenarioMeasurement.AtPercent): a ratio some pair really measured, and an exact one.
            sorted[ScenarioMeasurement.RankAtPercent(sorted.LongLength, 50)],
            sorted[rank - 1],
            sorted[^rank],
            coveragePerMille,
            sorted.Length);
    }

    private static MeasuredPair[] Sorted(IReadOnlyList<MeasuredPair> pairs)
    {
        var sorted = new MeasuredPair[pairs.Count];
        for (var pair = 0; pair < sorted.Length; pair++)
        {
            // The times come from the reports of two child processes, so they are external data: a pair that
            // measured nothing would divide by zero and order at random.
            var times = pairs[pair];
            if (times.BaseNanoseconds <= 0 || times.HeadNanoseconds <= 0)
            {
                throw new ArgumentException(
                    $"Pair {pair + 1} measured {times.BaseNanoseconds} ns against {times.HeadNanoseconds} ns, "
                    + "where a measured median is a positive number of nanoseconds.",
                    nameof(pairs));
            }

            sorted[pair] = times;
        }

        Array.Sort(sorted, MeasuredPair.ByRatio);
        return sorted;
    }

    /// <summary>
    /// Which order statistic of <paramref name="pairs"/> sorted pairs the interval's bounds are, counted in
    /// from each end, and what that interval's exact coverage is in per mille.
    /// </summary>
    /// <remarks>
    /// Each pair's ratio falls above or below the true median ratio by a coin flip, so the number falling
    /// below is Binomial(n, 1/2), and the interval from the rth smallest pair to the rth largest misses the
    /// median only when fewer than r or more than n-r fall below it. Its coverage is therefore
    /// 1 - 2 * P(fewer than r below), a sum of binomial terms and nothing about the times themselves - which
    /// is what makes the interval distribution-free (Burke, *Confidence Intervals for the Median and Other
    /// Percentiles*, STAT COE-Report-08-2016, appendix; work/bench-ab/progress.md, T2). The arithmetic is in
    /// whole numbers over a denominator of 2^n: the largest r for which 200 * (terms below r) is still within
    /// (100 - confidence) * 2^n.
    /// </remarks>
    private static (int Rank, int CoveragePerMille) BoundOf(int pairs)
    {
        var draws = Int128.One << pairs;
        var allowedMisses = (100 - ConfidencePercent) * draws;
        var misses = Int128.Zero;
        var binomial = Int128.One;
        var rank = 0;
        var covered = draws;
        for (var below = 0; below < pairs / 2; below++)
        {
            var wider = misses + binomial;
            if (200 * wider > allowedMisses)
            {
                break;
            }

            misses = wider;
            rank = below + 1;
            covered = draws - (2 * misses);

            // C(n, i+1) from C(n, i), exact at every step: the product is always a multiple of i+1.
            binomial = binomial * (pairs - below) / (below + 1);
        }

        // Rounded down, so the coverage a report prints is never more than the interval really has.
        return (rank, (int)(1000 * covered / draws));
    }
}
