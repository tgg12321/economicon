// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What the pairs of one scenario say about the build being judged, which is two judgements and not one: the
/// median of the pairs' ratios new/old against the base build's, with the interval around it, how often that
/// interval covers the true median and whether it clears the tolerance; and every one of the judged build's
/// own runs against the scenario's own budget and the zero-byte rule, which <c>--against</c> changes nothing
/// about (goal.md, *Done when*, item 3). A scenario passes only when both say so, and each is reported on its
/// own so that a slowdown against the base commit is never read as a broken absolute budget.
/// A ratio here is a number for a reader to read; the judgement itself was made on whole nanoseconds
/// (<see cref="MeasuredPair"/>). The two medians are the ones the median pair measured, so a reader can see
/// what the ratio is a ratio of.
/// </summary>
internal sealed record ScenarioComparison(
    string Scenario,
    bool WithinTheTolerance,
    IReadOnlyList<string> BudgetFailures,
    int Pairs,
    int CoveragePerMille,
    long BaseMedianNanoseconds,
    long HeadMedianNanoseconds,
    double MedianRatio,
    double LowerBoundRatio,
    double UpperBoundRatio)
{
    /// <summary>
    /// Whether every one of the judged build's runs was within the scenario's own budget and allocated
    /// nothing.
    /// </summary>
    public bool WithinItsOwnBudget => BudgetFailures.Count == 0;

    /// <summary>Whether the scenario passed, which takes both judgements.</summary>
    public bool Passes => WithinTheTolerance && WithinItsOwnBudget;

    /// <summary>
    /// What the pairs of one scenario say about the new code, judged against
    /// <paramref name="scenario"/>'s own budget as well as against the base build.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The pairs cannot be judged: too few or too many of them, or one that measured nothing
    /// (<see cref="PairedComparison.Of"/>).
    /// </exception>
    public static ScenarioComparison Of(ScenarioPairs pairs, BenchmarkScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        ArgumentNullException.ThrowIfNull(scenario);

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
            WhatItsOwnBudgetSays(scenario, pairs.HeadRuns),
            judged.Pairs,
            judged.CoveragePerMille,
            judged.MedianRatio.BaseNanoseconds,
            judged.MedianRatio.HeadNanoseconds,
            judged.MedianRatio.Ratio,
            judged.LowerBound.Ratio,
            judged.UpperBound.Ratio);
    }

    /// <summary>
    /// Every run of the judged build held to the scenario's own budget and the zero-byte rule, a line for
    /// each broken budget naming which run of how many broke it. Every run, and not one chosen from them:
    /// the pairs measured as many passes as they ran, the zero-byte rule is exact, and a budget a pass broke
    /// is evidence about this build whichever pass broke it
    /// (work/bench-ab/progress.md, *Decision: which of the judged build's runs is held to its own budget*).
    /// </summary>
    private static List<string> WhatItsOwnBudgetSays(
        BenchmarkScenario scenario, IReadOnlyList<ScenarioMeasurement> headRuns)
    {
        var broken = new List<string>();
        for (var run = 0; run < headRuns.Count; run++)
        {
            foreach (var brokenBudget in ScenarioJudgement.WhatItsOwnBudgetSays(scenario, headRuns[run]))
            {
                // Runs are counted from one in anything a reader sees, with the total beside them, as the
                // pairs of a comparison are (PairedRuns).
                broken.Add($"head run {run + 1} of {headRuns.Count}: {brokenBudget}");
            }
        }

        return broken;
    }

    /// <summary>
    /// Writes the scenario's line of the text report and, under it, the reasons it failed.
    /// <paramref name="baseCommit"/> is the commit it was judged against, which is what the reason names.
    /// </summary>
    public void WriteTo(TextWriter output, string baseCommit)
    {
        ArgumentNullException.ThrowIfNull(output);

        output.WriteLine(
            $"{(Passes ? "ok" : "FAILED"),-8}{Scenario}: ratio {Rounded(MedianRatio)}, interval "
            + $"{Rounded(LowerBoundRatio)} to {Rounded(UpperBoundRatio)} at {CoveragePerMille} per mille, "
            + $"base median {BaseMedianNanoseconds} ns, head median {HeadMedianNanoseconds} ns, {Pairs} pairs");

        // The two judgements are reported apart: one line for a slowdown against the base commit, one for
        // each budget of this build's own that a run of it broke. A reader of a failed scenario can then see
        // which of the two it was, and a build that broke both says both.
        if (!WithinTheTolerance)
        {
            output.WriteLine(
                $"{ScenarioReport.ReasonIndent}the whole interval is above the "
                + $"{PairedComparison.TolerancePercent} % tolerance, so this build is slower here than "
                + $"{baseCommit}.");
        }

        foreach (var brokenBudget in BudgetFailures)
        {
            output.WriteLine(ScenarioReport.ReasonIndent + brokenBudget);
        }
    }

    // Three decimals, and invariantly: a tenth of a percent is finer than the tolerance and finer than the
    // 0.87 % noise floor T1 measured, and a report is never read through a culture.
    private static string Rounded(double ratio) => ratio.ToString("F3", CultureInfo.InvariantCulture);
}
