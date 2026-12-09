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

    private static IEnumerable<(string File, int Number, string Text)> WorkflowLines() =>
        from path in Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, ".github", "workflows"), "*.yml")
            .Order(StringComparer.Ordinal)
        from line in File.ReadAllLines(path).Select((text, index) => (Number: index + 1, Text: text))
        select (Path.GetFileName(path), line.Number, line.Text);
}
