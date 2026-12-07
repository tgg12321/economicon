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
}
