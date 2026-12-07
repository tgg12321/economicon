// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The runs of the build an A/B comparison judges, held to a scenario's own budget and the zero-byte rule,
/// which <c>--against</c> changes nothing about (goal.md, *Done when*, item 3). Read both by a scenario the
/// two builds could be compared on (<see cref="ScenarioComparison"/>) and by one only this build has
/// (<see cref="ScenarioNotCompared"/>), which has no ratio but the same budget.
/// </summary>
internal static class JudgedRuns
{
    /// <summary>
    /// A line for each broken budget, naming which run of how many broke it. Every run, and not one chosen
    /// from them: the pairs measured as many passes as they ran, the zero-byte rule is exact, and a budget a
    /// pass broke is evidence about this build whichever pass broke it
    /// (work/bench-ab/progress.md, *Decision: which of the judged build's runs is held to its own budget*).
    /// </summary>
    public static List<string> WhatTheirOwnBudgetSays(
        BenchmarkScenario scenario, IReadOnlyList<ScenarioMeasurement> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);

        var broken = new List<string>();
        for (var run = 0; run < runs.Count; run++)
        {
            foreach (var brokenBudget in ScenarioJudgement.WhatItsOwnBudgetSays(scenario, runs[run]))
            {
                // Runs are counted from one in anything a reader sees, with the total beside them, as the
                // pairs of a comparison are (PairedRuns).
                broken.Add($"head run {run + 1} of {runs.Count}: {brokenBudget}");
            }
        }

        return broken;
    }

    /// <summary>
    /// The worst each of a scenario's four other numbers reached over the judged build's runs, which is the
    /// highest in all four cases: a longer time, more hitches and more bytes are all worse. Taken number by
    /// number and not from one chosen run, because three of them are judged that way - every run is held to
    /// the 99th percentile, the maximum and the zero-byte rule and any one over them fails the scenario
    /// (<see cref="ScenarioJudgement.WhatItsOwnBudgetSays"/>) - so those three are the numbers the verdict
    /// turned on. Hitches are judged by no budget at all: the worst is reported beside them because a build
    /// whose worst run stuttered is worth seeing whether or not it failed
    /// (work/bench-ab/progress.md, T16 and T20).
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
}
