// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a scenario's <see cref="MedianLimit"/> was read against in one pass: the scenario it names, that
/// scenario's median, this scenario's median as a share of it, and the most that share may be. The share is
/// none when the other median is 0 ns, which nothing is a share of. The two shares are for a reader; the
/// verdict is taken in whole nanoseconds (<see cref="ScenarioJudgement"/>).
/// </summary>
public sealed record MedianLimitReading(string OfScenario, long OfMedianNanoseconds, double? Ratio, double Limit)
{
    // Three decimals: a thousandth of the other median is finer than any limit stated in whole percent.
    private const int RatioDecimals = 3;
    private const double PercentPerWhole = 100.0;

    /// <summary>
    /// The reading of <paramref name="limit"/> for a scenario whose median was
    /// <paramref name="medianNanoseconds"/>, against the <paramref name="ofMedianNanoseconds"/> the scenario
    /// it names measured.
    /// </summary>
    public static MedianLimitReading Of(MedianLimit limit, long medianNanoseconds, long ofMedianNanoseconds)
    {
        ArgumentNullException.ThrowIfNull(limit);

        return new(
            limit.OfScenario,
            ofMedianNanoseconds,
            ofMedianNanoseconds == 0
                ? null
                : Math.Round(medianNanoseconds / (double)ofMedianNanoseconds, RatioDecimals),
            limit.Percent / PercentPerWhole);
    }

    /// <summary>The line the text report prints for it under the scenario whose median it limits.</summary>
    public string LineFor(string scenario, long medianNanoseconds)
    {
        var limit = Limit.ToString("0.###", CultureInfo.InvariantCulture);
        return Ratio is { } ratio
            ? $"{scenario}: the median of {medianNanoseconds} ns is "
                + $"{ratio.ToString("0.000", CultureInfo.InvariantCulture)} of {OfScenario}'s median of "
                + $"{OfMedianNanoseconds} ns; its limit is {limit}."
            : $"{scenario}: the median of {medianNanoseconds} ns is read against {OfScenario}'s median of "
                + $"0 ns, which nothing is a share of; its limit is {limit}.";
    }
}
