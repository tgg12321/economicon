// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the workflow files must keep saying. A gate that is allowed to fail is worse than no gate: the run
/// goes green and nobody reads the step. The checks a workflow's own logic needs are in CompareTrailsTests.
/// </summary>
public class CiWorkflowTests
{
    [Test]
    public void Workflows_LetNoStepOrJobFailWithoutFailingTheRun()
    {
        var allowedToFail = WorkflowLines()
            .Where(line => line.Text.Contains("continue-on-error", StringComparison.Ordinal))
            .Select(line => $"{line.File}:{line.Number}: {line.Text.Trim()}")
            .ToArray();

        Assert.That(allowedToFail, Is.Empty);
    }

    // The nightly benchmark judges a build against another build and reads no stored baseline. Recording one
    // on a CI runner would store a number no later run can be held to - the runners of one label are not one
    // CPU model - and a job that records on its way to green is how a budget quietly gets looser. Only the
    // owner records a baseline (goal.md, *Owner decides*).
    [Test]
    public void Workflows_RecordNoBaseline()
    {
        var recording = WorkflowLines()
            // A comment is prose and runs nothing: the workflows say in one why they never record.
            .Where(line => !line.Text.TrimStart().StartsWith('#'))
            .Where(line => line.Text.Contains("--record", StringComparison.Ordinal))
            .Select(line => $"{line.File}:{line.Number}: {line.Text.Trim()}")
            .ToArray();

        Assert.That(recording, Is.Empty);
    }

    // Hosted runners, the two-core Windows one above all, ran builds and gate runs the tests start past the
    // timeouts the owner's PC needs (owner, 2026-12-12). The check job lengthens them through this variable;
    // a renamed variable on either side would quietly put the runners back on the owner's timeouts.
    [Test]
    public void CheckWorkflow_ScalesTheTimeoutsOfTheProgramsTestsStart()
    {
        var naming = WorkflowLines()
            .Where(line => string.Equals(line.File, "ci.yml", StringComparison.Ordinal))
            .Where(line => line.Text.TrimStart().StartsWith($"{ChildProcessTimeout.Variable}:", StringComparison.Ordinal));

        Assert.That(naming, Is.Not.Empty);
    }

    private static IEnumerable<(string File, int Number, string Text)> WorkflowLines() =>
        from path in Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, ".github", "workflows"), "*.yml")
            .Order(StringComparer.Ordinal)
        from line in File.ReadAllLines(path).Select((text, index) => (Number: index + 1, Text: text))
        select (Path.GetFileName(path), line.Number, line.Text);
}
