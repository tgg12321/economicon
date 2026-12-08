// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a comparison reports for a scenario only one of the two builds has
/// (<see cref="ScenarioOfOneBuild"/>): no ratio, because there is no pair to take one from, and - where it is
/// the judged build that has it - every one of its runs read against the zero-byte rule and the scenario's
/// own time budgets all the same, so a scenario added since the base commit is read exactly as a compared
/// one is (<see cref="JudgedRuns"/>). With no ratio to read, the zero-byte rule is the whole of its verdict.
/// It is in the report and in the count either way, so a scenario the two commits disagree about is never
/// missing from a comparison without a word.
/// </summary>
/// <param name="Scenario">The scenario's <c>pack:name</c>.</param>
/// <param name="MeasuredBy">Which of the two builds has it.</param>
/// <param name="Runs">How many runs the build that has it measured, which is one a pair.</param>
/// <param name="BrokenBudgets">
/// A line for each time budget of its own that a run of the judged build broke, which this mode reports and
/// does not fail on; none where only the base build has it.
/// </param>
/// <param name="AllocationFailures">
/// A line for each run of the judged build that allocated; none where only the base build has it.
/// </param>
internal sealed record ScenarioNotCompared(
    string Scenario,
    ComparedBuild MeasuredBy,
    int Runs,
    IReadOnlyList<string> BrokenBudgets,
    IReadOnlyList<string> AllocationFailures)
{
    /// <summary>Whether it passed, which here is the zero-byte rule alone.</summary>
    public bool Passes => AllocationFailures.Count == 0;

    /// <summary>
    /// A scenario only the judged build has, with its runs read against <paramref name="declared"/>'s
    /// zero-byte rule, which judges it, and its own time budgets, which are reported.
    /// </summary>
    public static ScenarioNotCompared OfThisBuild(ScenarioOfOneBuild only, BenchmarkScenario declared)
    {
        ArgumentNullException.ThrowIfNull(only);

        var (brokenBudgets, allocationFailures) = JudgedRuns.WhatTheirOwnNumbersSay(declared, only.Runs);
        return new ScenarioNotCompared(
            only.Scenario, ComparedBuild.Head, only.Runs.Count, brokenBudgets, allocationFailures);
    }

    /// <summary>
    /// A scenario only the base build has: this build never measured it, so there is nothing of it to hold to
    /// a budget, and this build's own suite does not declare one for it either.
    /// </summary>
    public static ScenarioNotCompared OfTheBaseBuild(ScenarioOfOneBuild only)
    {
        ArgumentNullException.ThrowIfNull(only);

        return new ScenarioNotCompared(only.Scenario, ComparedBuild.Base, only.Runs.Count, [], []);
    }

    /// <summary>
    /// Writes the scenario's line of the text report and, under it, why it was not compared, any run of this
    /// build that allocated, and any time budget of its own that a run of it broke.
    /// <paramref name="baseCommit"/> is the commit the rest of the suite was judged against.
    /// </summary>
    public void WriteTo(TextWriter output, string baseCommit)
    {
        ArgumentNullException.ThrowIfNull(output);

        var measuredBy = MeasuredBy == ComparedBuild.Head ? "this build" : baseCommit;
        output.WriteLine(
            $"{(Passes ? "ok" : "FAILED"),-8}{Scenario}: not compared, {Runs} runs of {measuredBy} measured");
        output.WriteLine(ScenarioReport.ReasonIndent + Why(baseCommit));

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

    // Why there is no ratio, said from the side of the build that has the scenario: the one this build has is
    // still held to the zero-byte rule, and the one only the base commit has has nothing of this build in it.
    private string Why(string baseCommit) =>
        MeasuredBy == ComparedBuild.Head
            ? $"only this build measured it, so there is nothing of {baseCommit} to compare with; the "
                + "zero-byte rule still holds, and its own budget is reported."
            : $"only {baseCommit} measured it, so there is nothing of this build to compare or to judge.";
}
