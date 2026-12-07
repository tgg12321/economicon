// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a comparison reports for a scenario only one of the two builds has
/// (<see cref="ScenarioOfOneBuild"/>): no ratio, because there is no pair to take one from, and - where it is
/// the judged build that has it - every one of its runs held to its own budget and the zero-byte rule all the
/// same, so a scenario added since the base commit cannot escape them. It is in the report and in the count
/// either way, so a scenario the two commits disagree about is never missing from a comparison without a word.
/// </summary>
/// <param name="Scenario">The scenario's <c>pack:name</c>.</param>
/// <param name="MeasuredBy">Which of the two builds has it.</param>
/// <param name="Runs">How many runs the build that has it measured, which is one a pair.</param>
/// <param name="BudgetFailures">
/// A line for each budget of its own that a run of the judged build broke; none where only the base build
/// has it.
/// </param>
internal sealed record ScenarioNotCompared(
    string Scenario, ComparedBuild MeasuredBy, int Runs, IReadOnlyList<string> BudgetFailures)
{
    /// <summary>Whether it passed, which here is its own budget alone.</summary>
    public bool Passes => BudgetFailures.Count == 0;

    /// <summary>
    /// A scenario only the judged build has, with its runs held to <paramref name="declared"/>'s own budget.
    /// </summary>
    public static ScenarioNotCompared OfThisBuild(ScenarioOfOneBuild only, BenchmarkScenario declared)
    {
        ArgumentNullException.ThrowIfNull(only);

        return new ScenarioNotCompared(
            only.Scenario,
            ComparedBuild.Head,
            only.Runs.Count,
            JudgedRuns.WhatTheirOwnBudgetSays(declared, only.Runs));
    }

    /// <summary>
    /// A scenario only the base build has: this build never measured it, so there is nothing of it to hold to
    /// a budget, and this build's own suite does not declare one for it either.
    /// </summary>
    public static ScenarioNotCompared OfTheBaseBuild(ScenarioOfOneBuild only)
    {
        ArgumentNullException.ThrowIfNull(only);

        return new ScenarioNotCompared(only.Scenario, ComparedBuild.Base, only.Runs.Count, []);
    }

    /// <summary>
    /// Writes the scenario's line of the text report and, under it, why it was not compared and any budget of
    /// this build's own that a run of it broke. <paramref name="baseCommit"/> is the commit the rest of the
    /// suite was judged against.
    /// </summary>
    public void WriteTo(TextWriter output, string baseCommit)
    {
        ArgumentNullException.ThrowIfNull(output);

        var measuredBy = MeasuredBy == ComparedBuild.Head ? "this build" : baseCommit;
        output.WriteLine(
            $"{(Passes ? "ok" : "FAILED"),-8}{Scenario}: not compared, {Runs} runs of {measuredBy} measured");
        output.WriteLine(ScenarioReport.ReasonIndent + Why(baseCommit));

        foreach (var brokenBudget in BudgetFailures)
        {
            output.WriteLine(ScenarioReport.ReasonIndent + brokenBudget);
        }
    }

    // Why there is no ratio, said from the side of the build that has the scenario: the one this build has is
    // still held to its own budget, and the one only the base commit has has nothing of this build in it.
    private string Why(string baseCommit) =>
        MeasuredBy == ComparedBuild.Head
            ? $"only this build measured it, so there is nothing of {baseCommit} to compare with; its own "
                + "budget and the zero-byte rule still hold."
            : $"only {baseCommit} measured it, so there is nothing of this build to compare or to judge.";
}
