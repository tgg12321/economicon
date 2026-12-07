// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Cli;

/// <summary>
/// What the pairs of one scenario say about the build being judged: the median of their ratios new/old, the
/// interval around it, how often that interval covers the true median, and whether it clears the tolerance.
/// A ratio here is a number for a reader to read; the judgement itself was made on whole nanoseconds
/// (<see cref="MeasuredPair"/>). The two medians are the ones the median pair measured, so a reader can see
/// what the ratio is a ratio of.
/// </summary>
internal sealed record ScenarioComparison(
    string Scenario,
    bool Passes,
    int Pairs,
    int CoveragePerMille,
    long BaseMedianNanoseconds,
    long HeadMedianNanoseconds,
    double MedianRatio,
    double LowerBoundRatio,
    double UpperBoundRatio)
{
    /// <summary>What the pairs of one scenario say about the new code.</summary>
    /// <exception cref="ArgumentException">
    /// The pairs cannot be judged: too few or too many of them, or one that measured nothing
    /// (<see cref="PairedComparison.Of"/>).
    /// </exception>
    public static ScenarioComparison Of(ScenarioPairs pairs)
    {
        ArgumentNullException.ThrowIfNull(pairs);

        PairedComparison judged;
        try
        {
            judged = PairedComparison.Of(pairs.Pairs);
        }
        catch (ArgumentException cannotBeJudged)
        {
            // Which scenario it was is the one thing the judgement itself cannot say, and a comparison of a
            // whole suite judges many: it is added here, where the name is.
            throw new ArgumentException(
                $"What the two builds measured for '{pairs.Scenario}' cannot be judged: "
                + cannotBeJudged.Message,
                nameof(pairs),
                cannotBeJudged);
        }

        return new ScenarioComparison(
            pairs.Scenario,
            judged.Passes,
            judged.Pairs,
            judged.CoveragePerMille,
            judged.MedianRatio.BaseNanoseconds,
            judged.MedianRatio.HeadNanoseconds,
            judged.MedianRatio.Ratio,
            judged.LowerBound.Ratio,
            judged.UpperBound.Ratio);
    }

    /// <summary>
    /// Writes the scenario's line of the text report and, under it, the reason it failed.
    /// <paramref name="baseCommit"/> is the commit it was judged against, which is what the reason names.
    /// </summary>
    public void WriteTo(TextWriter output, string baseCommit)
    {
        ArgumentNullException.ThrowIfNull(output);

        output.WriteLine(
            $"{(Passes ? "ok" : "FAILED"),-8}{Scenario}: ratio {Rounded(MedianRatio)}, interval "
            + $"{Rounded(LowerBoundRatio)} to {Rounded(UpperBoundRatio)} at {CoveragePerMille} per mille, "
            + $"base median {BaseMedianNanoseconds} ns, head median {HeadMedianNanoseconds} ns, {Pairs} pairs");

        // The whole interval above the tolerance is the only way a scenario fails a comparison, so the
        // reason says which it is and against what (PairedComparison.Passes).
        if (!Passes)
        {
            output.WriteLine(
                $"{ScenarioReport.ReasonIndent}the whole interval is above the "
                + $"{PairedComparison.TolerancePercent} % tolerance, so this build is slower here than "
                + $"{baseCommit}.");
        }
    }

    // Three decimals, and invariantly: a tenth of a percent is finer than the tolerance and finer than the
    // 0.87 % noise floor T1 measured, and a report is never read through a culture.
    private static string Rounded(double ratio) => ratio.ToString("F3", CultureInfo.InvariantCulture);
}
