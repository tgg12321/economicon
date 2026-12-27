// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What the pairs of one scenario say about the build being judged: the median of the pairs' ratios new/old
/// against the base build's, with the interval around it, how often that interval covers the true median and
/// whether it clears the tolerance; and every one of the judged build's own runs against the zero-byte rule
/// and against the scenario's own time budgets. The scenario passes when the tolerance and the zero-byte
/// rule say so, which is the whole of what a comparison is judged on (the owner's answer to Q3,
/// work/bench-ab/questions.md); a time over the scenario's own budget is reported and fails nothing here,
/// where the plain verb fails on it. Each is reported on its own, so a slowdown against the base commit is
/// never read as a broken absolute budget nor the other way round.
/// A ratio here is a number for a reader to read; the judgement itself was made on whole nanoseconds
/// (<see cref="MeasuredPair"/>). The two medians are the ones the median pair measured, so a reader can see
/// what the ratio is a ratio of. Beside the two medians, the worst each of the judged build's four other
/// numbers reached over its runs (<see cref="JudgedRuns.WorstOf"/>): the highest 99th percentile and the
/// longest tick in nanoseconds, the most hitches and the most bytes any one run of it had.
/// </summary>
internal sealed record ScenarioComparison(
    string Scenario,
    bool WithinTheTolerance,
    IReadOnlyList<string> BrokenBudgets,
    IReadOnlyList<string> AllocationFailures,
    int Pairs,
    int CoveragePerMille,
    long BaseMedianNanoseconds,
    long HeadMedianNanoseconds,
    double MedianRatio,
    double LowerBoundRatio,
    double UpperBoundRatio,
    long WorstPercentile99Nanoseconds,
    long WorstMaximumNanoseconds,
    int WorstHitches,
    long WorstAllocatedBytes)
{
    /// <summary>
    /// Whether every one of the judged build's runs was within the scenario's own time budgets. Reported,
    /// and not part of the verdict: a comparison answers whether this build got slower than the base commit,
    /// and the absolute budgets are the plain verb's gate (the owner's answer to Q3).
    /// </summary>
    public bool WithinItsOwnBudget => BrokenBudgets.Count == 0;

    /// <summary>Whether every one of the judged build's runs allocated nothing, which is exact.</summary>
    public bool AllocatedNothing => AllocationFailures.Count == 0;

    /// <summary>
    /// Whether a slowdown past the tolerance is reported and fails nothing, which is a nightly comparison
    /// (<c>--nightly</c>): speed is judged on the owner's PC and a hosted runner only points at it (the owner,
    /// 2026-12-27).
    /// </summary>
    public bool ASlowdownIsANote { get; init; }

    /// <summary>Whether the scenario passed: the tolerance and the zero-byte rule, and nothing else.</summary>
    public bool Passes => (WithinTheTolerance || ASlowdownIsANote) && AllocatedNothing;

    /// <summary>
    /// What the pairs of one scenario say about the new code: judged against the base build and the
    /// zero-byte rule, and read against <paramref name="scenario"/>'s own time budgets, which are reported.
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

        var worst = JudgedRuns.WorstOf(pairs.HeadRuns);
        var (brokenBudgets, allocationFailures) =
            JudgedRuns.WhatTheirOwnNumbersSay(scenario, pairs.HeadRuns);
        return new ScenarioComparison(
            pairs.Scenario,
            judged.Passes,
            brokenBudgets,
            allocationFailures,
            judged.Pairs,
            judged.CoveragePerMille,
            judged.MedianRatio.BaseNanoseconds,
            judged.MedianRatio.HeadNanoseconds,
            judged.MedianRatio.Ratio,
            judged.LowerBound.Ratio,
            judged.UpperBound.Ratio,
            worst.Percentile99Nanoseconds,
            worst.MaximumNanoseconds,
            worst.Hitches,
            worst.AllocatedBytes);
    }

    /// <summary>
    /// Writes the scenario's line of the text report and, under it, the reasons it failed and then the time
    /// budgets this mode only reports, which an <c>ok</c> scenario can have too.
    /// <paramref name="baseCommit"/> is the commit it was judged against, which is what the reason names.
    /// </summary>
    public void WriteTo(TextWriter output, string baseCommit)
    {
        ArgumentNullException.ThrowIfNull(output);

        // The four numbers close the line in the words the plain verb prints them in (ScenarioReport), so
        // one reader reads both reports; why they are the worst of the runs is at JudgedRuns.WorstOf.
        output.WriteLine(
            $"{(Passes ? "ok" : "FAILED"),-8}{Scenario}: ratio {Rounded(MedianRatio)}, interval "
            + $"{Rounded(LowerBoundRatio)} to {Rounded(UpperBoundRatio)} at {CoveragePerMille} per mille, "
            + $"base median {BaseMedianNanoseconds} ns, head median {HeadMedianNanoseconds} ns, {Pairs} pairs"
            + $"; this build at worst: 99th percentile {WorstPercentile99Nanoseconds} ns, "
            + $"maximum {WorstMaximumNanoseconds} ns, hitches {WorstHitches}, bytes {WorstAllocatedBytes}");

        // The readings are reported apart, the two the scenario failed on first: one line for a slowdown
        // against the base commit, one for each run of this build that allocated, and then, under a line
        // saying that they fail nothing here, each time budget of its own that a run of it broke.
        if (!WithinTheTolerance)
        {
            output.WriteLine(
                $"{ScenarioReport.ReasonIndent}{(ASlowdownIsANote ? "note, fails nothing: " : string.Empty)}the whole interval is above the "
                + $"{PairedComparison.TolerancePercent} % tolerance, so this build is slower here than "
                + $"{baseCommit}.");
        }

        foreach (var allocated in AllocationFailures)
        {
            output.WriteLine(ScenarioReport.ReasonIndent + allocated);
        }

        if (BrokenBudgets.Count != 0)
        {
            output.WriteLine(ScenarioReport.ReasonIndent + JudgedRuns.BudgetsAreReported);
            foreach (var brokenBudget in BrokenBudgets)
            {
                output.WriteLine(ScenarioReport.ReasonIndent + brokenBudget);
            }
        }
    }

    // Three decimals, and invariantly: a tenth of a percent is finer than the tolerance and finer than the
    // 0.87 % noise floor T1 measured, and a report is never read through a culture.
    private static string Rounded(double ratio) => ratio.ToString("F3", CultureInfo.InvariantCulture);
}
