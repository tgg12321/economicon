// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The runs of the build an A/B comparison judges, read against the scenario's own numbers, which it reads
/// two ways: the zero-byte rule, which is the whole of what the comparison's verdict makes of those runs,
/// and the scenario's own time budgets, which it reports without failing on them (the owner's answer to Q3,
/// work/bench-ab/questions.md; the plain verb still fails on both). Read both by a scenario the two builds
/// could be compared on (<see cref="ScenarioComparison"/>) and by one only this build has
/// (<see cref="ScenarioNotCompared"/>), which has no ratio but the same two readings.
/// </summary>
internal static class JudgedRuns
{
    /// <summary>
    /// The line a report prints above the time budgets the judged build's runs broke, so that budgets under
    /// a scenario the comparison calls "ok" are not read as the reasons it failed.
    /// </summary>
    public const string BudgetsAreReported =
        "over its own budget, which this mode reports and does not fail on:";

    /// <summary>
    /// What the judged build's runs say about themselves, the two readings apart: a line for each time
    /// budget a run broke, and a line for each run that allocated. Every run, and not one chosen from them:
    /// the pairs measured as many passes as they ran, the zero-byte rule is exact, and a budget a pass broke
    /// is worth reporting whichever pass broke it
    /// (work/bench-ab/progress.md, *Decision: which of the judged build's runs is held to its own budget*).
    /// </summary>
    public static (List<string> BrokenBudgets, List<string> AllocationFailures) WhatTheirOwnNumbersSay(
        BenchmarkScenario scenario, IReadOnlyList<ScenarioMeasurement> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);

        var brokenBudgets = new List<string>();
        var allocationFailures = new List<string>();
        for (var run = 0; run < runs.Count; run++)
        {
            foreach (var brokenBudget in ScenarioJudgement.WhatItsTimeBudgetsSay(scenario, runs[run]))
            {
                brokenBudgets.Add(WhichRun(run, runs.Count, brokenBudget));
            }

            if (ScenarioJudgement.WhatTheZeroByteRuleSays(scenario, runs[run]) is { } allocated)
            {
                allocationFailures.Add(WhichRun(run, runs.Count, allocated));
            }
        }

        return (brokenBudgets, allocationFailures);
    }

    /// <summary>
    /// The worst each of a scenario's four other numbers reached over the judged build's runs, which is the
    /// highest in all four cases: a longer time, more hitches and more bytes are all worse. Taken number by
    /// number and not from one chosen run, because that is how each is read - every run is read against the
    /// 99th percentile, the maximum and the zero-byte rule, so the worst is what a reader of any of the
    /// three wants. Only the bytes are a verdict: a run that allocated fails the scenario, where a time over
    /// its budget is reported and fails nothing (the owner's answer to Q3) and hitches are read by no budget
    /// at all. All four are reported because a build whose worst run was slow or stuttered is worth seeing
    /// whether or not it failed (work/bench-ab/progress.md, T16 and T20).
    /// </summary>
    public static (long Percentile99Nanoseconds, long MaximumNanoseconds, int Hitches, long AllocatedBytes) WorstOf(
        IReadOnlyList<ScenarioMeasurement> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);

        var worst = (Percentile99Nanoseconds: 0L, MaximumNanoseconds: 0L, Hitches: 0, AllocatedBytes: 0L);
        foreach (var run in runs)
        {
            worst.Percentile99Nanoseconds = long.Max(worst.Percentile99Nanoseconds, run.Percentile99Nanoseconds);
            worst.MaximumNanoseconds = long.Max(worst.MaximumNanoseconds, run.MaximumNanoseconds);
            worst.Hitches = int.Max(worst.Hitches, run.Hitches);
            worst.AllocatedBytes = long.Max(worst.AllocatedBytes, run.AllocatedBytes);
        }

        return worst;
    }

    // Runs are counted from one in anything a reader sees, with the total beside them, as the pairs of a
    // comparison are (PairedRuns).
    private static string WhichRun(int run, int runs, string line) => $"head run {run + 1} of {runs}: {line}";
}
