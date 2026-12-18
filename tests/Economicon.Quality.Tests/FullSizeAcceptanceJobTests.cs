// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The full-size acceptance job of <c>.github/workflows/ci.yml</c> and the case table of
/// <c>.github/full-size-acceptance.ps1</c>, as text. That job is the only place the M2 proofs run at the
/// scenario's own size, so what it must never do - inherit the reduced entity count the rest of the workflow
/// runs at, judge a time budget by a shared runner's clock, or pass with evidence missing - is pinned here
/// instead of being left to one run to show (goal.md, <c>CI runs the full acceptance cases</c>).
/// </summary>
public class FullSizeAcceptanceJobTests
{
    private const string Job = "full-size-acceptance";

    /// <summary>The variable the rest of the workflow runs the core-load proofs at a smaller size with.</summary>
    private const string EntityCount = "ECONOMICON_CI_ENTITIES";

    /// <summary>The category a test carries when its verdict is a time budget measured on the owner's PC.</summary>
    private const string PcBudget = "PcBudget";

    /// <summary>The acceptance cases the goal names, in the order the script runs them.</summary>
    private static readonly string[] Cases = ["core-load", "stores", "save-round-trip"];

    private static readonly string[] Workflow =
        File.ReadAllLines(Path.Combine(Worktree.Root, ".github", "workflows", "ci.yml"));

    private static readonly string[] Script =
        File.ReadAllLines(Path.Combine(Worktree.Root, ".github", "full-size-acceptance.ps1"));

    // The whole point of the job: the workflow sets the reduced count for every job, and this one must undo
    // it. A job that merely forgot to would run the "full-size" proofs at a tenth of the size and pass.
    [Test]
    public void FullSizeJob_UndoesTheWorkflowsReducedEntityCount()
    {
        var job = JobLines();

        Assert.Multiple(() =>
        {
            Assert.That(job, Is.Not.Empty, $"the workflow has no {Job} job");
            Assert.That(Workflow.Select(Trimmed), Does.Contain($"{EntityCount}: 10000"));
            Assert.That(job.Select(Trimmed), Does.Contain($"{EntityCount}: ''"));
        });
    }

    [Test]
    public void FullSizeJob_RunsTheAcceptanceScript_UnderATimeoutOfItsOwn()
    {
        var job = JobLines();

        Assert.Multiple(() =>
        {
            Assert.That(job, Has.Some.Contains("full-size-acceptance.ps1"));
            Assert.That(job.Select(Trimmed), Has.Some.StartsWith("timeout-minutes:"));
        });
    }

    // goal.md asks the job to fail when an artifact is missing. The default of the upload only warns, which
    // would leave a goal item answered by a run whose evidence nobody has.
    [Test]
    public void FullSizeJob_UploadsItsEvidence_AndIsRedWhenNoneArrived()
    {
        var job = JobLines();

        Assert.Multiple(() =>
        {
            Assert.That(job, Has.Some.Contains("actions/upload-artifact@v7"));
            Assert.That(job.Select(Trimmed), Does.Contain("if-no-files-found: error"));
        });
    }

    [Test]
    public void FullSizeCases_AreTheProofsTheGoalNames_AndNoOther() =>
        Assert.That(CaseNames(), Is.EqualTo(Cases));

    /// <summary>
    /// goal.md judges the PC timing budgets on the owner's PC and lets CI only record its own timings. The
    /// case filters leave every test whose verdict is such a budget out of the run, so a budget cannot be
    /// judged by a shared runner's clock even if one is added to a class the job does run.
    /// </summary>
    [Test]
    public void FullSizeCases_LeaveEveryTimeBudgetToTheOwnersPc()
    {
        var filters = Lines(Script, "Filter =");

        Assert.Multiple(() =>
        {
            Assert.That(filters, Has.Count.EqualTo(Cases.Length));
            Assert.That(filters, Is.All.Contain($"TestCategory!={PcBudget}"));
        });
    }

    /// <summary>
    /// The one way a step could still judge a time against a stored number: the benchmark pass, whose exit
    /// code is its budget. The job runs tests and nothing else.
    /// </summary>
    [Test]
    public void FullSizeAcceptance_RunsNoProgramThatJudgesAMeasuredTime()
    {
        var commands = Script
            .Where(line => !Trimmed(line).StartsWith('#'))
            .Where(line => line.Contains("dotnet ", StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(commands, Is.Not.Empty);
            Assert.That(commands, Is.All.Contain("dotnet test"));
            Assert.That(JobLines(), Has.None.Contains("--against"));
            Assert.That(JobLines(), Has.None.Contains("bench"));
        });
    }

    /// <summary>The lines of the job, from its name to the line that opens the next job.</summary>
    private static string[] JobLines()
    {
        var opened = Array.FindIndex(Workflow, line => string.Equals(line, $"  {Job}:", StringComparison.Ordinal));
        if (opened < 0)
        {
            return [];
        }

        var after = Array.FindIndex(
            Workflow, opened + 1, line => line.Length > 2 && line.StartsWith("  ", StringComparison.Ordinal)
                && !char.IsWhiteSpace(line[2]));
        return Workflow[opened..(after < 0 ? Workflow.Length : after)];
    }

    /// <summary>The case names of the script's table, in the order it holds them.</summary>
    private static string[] CaseNames() =>
        [.. Lines(Script, "Name =").Select(line => line.Split('\'')[1])];

    private static List<string> Lines(string[] file, string opening) =>
        [.. file.Where(line => Trimmed(line).StartsWith(opening, StringComparison.Ordinal))];

    private static string Trimmed(string line) => line.Trim();
}
