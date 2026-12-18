// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Cli;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the workflow files must keep saying. A gate that is allowed to fail is worse than no gate: the run
/// goes green and nobody reads the step. The checks a workflow's own logic needs are in CompareTrailsTests.
/// </summary>
public class CiWorkflowTests
{
    // The whole of what the nightly benchmark may say after the suite: a comparison and a machine-readable
    // report, and nothing that narrows what is measured.
    private static readonly string[] NightlyBenchOptions = ["--against", "--json"];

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

    // Design section 9's nightly job is the only benchmark that runs unattended, and it measures the engine
    // suite whole or it measures nothing worth reading: a run narrowed to a handful of scenarios would let a
    // slowdown anywhere else sit unseen until the owner next benchmarks by hand. The suite word has to be the
    // suite's own name, and nothing may stand beside --against and --json, so neither a renamed suite nor a
    // later filter can quietly shrink what the night judges.
    [Test]
    public void NightlyWorkflow_JudgesTheWholeEngineSuite()
    {
        var invocations = WorkflowLines()
            .Where(line => string.Equals(line.File, "nightly.yml", StringComparison.Ordinal))
            .Where(line => !line.Text.TrimStart().StartsWith('#'))
            .Where(line => line.Text.Contains(" bench ", StringComparison.Ordinal))
            .Select(line => line.Text.Trim())
            .ToArray();

        Assert.That(invocations, Has.Length.EqualTo(1), "nightly.yml runs the bench verb exactly once");

        var words = invocations[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var suite = Array.IndexOf(words, "bench") + 1;
        var options = words
            .Skip(suite + 1)
            .TakeWhile(word => !word.StartsWith('>'))
            .Where(word => word.StartsWith("--", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(words[suite], Is.EqualTo(EngineSuite.Name));
            Assert.That(options, Is.EquivalentTo(NightlyBenchOptions));
        });
    }

    // Each machine's fingerprint file is two writes: the generated packs the CLI makes, then the sample packs
    // the engine ships. A job that did only the first would upload a file the comparison is happy with and
    // the sample packs would go unchecked on that machine, which is the half the goal asks for.
    [Test]
    public void Workflows_WriteTheSampleFingerprintsIntoEveryFingerprintFileTheyCompare()
    {
        var generated = FingerprintFilesWrittenBy("hash-trail");
        var samples = FingerprintFilesWrittenBy("sample-fingerprints.ps1");

        Assert.Multiple(() =>
        {
            Assert.That(generated, Is.Not.Empty);
            Assert.That(samples, Is.EqualTo(generated));
        });
    }

    /// <summary>
    /// Every fingerprint file a command writes, by name, so two commands that must write the same files can
    /// be held against each other.
    /// </summary>
    private static string[] FingerprintFilesWrittenBy(string command) =>
    [
        .. WorkflowLines()
            .Where(line => !line.Text.TrimStart().StartsWith('#'))
            .Where(line => line.Text.Contains(command, StringComparison.Ordinal))
            .Select(line => FingerprintFileIn(line.Text))
            .OfType<string>()
            .Order(StringComparer.Ordinal),
    ];

    private static string? FingerprintFileIn(string text)
    {
        var start = text.IndexOf("fingerprint-", StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        var end = text.IndexOf(".txt", start, StringComparison.Ordinal);
        return end < 0 ? null : text[start..(end + ".txt".Length)];
    }

    private static IEnumerable<(string File, int Number, string Text)> WorkflowLines() =>
        from path in Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, ".github", "workflows"), "*.yml")
            .Order(StringComparer.Ordinal)
        from line in File.ReadAllLines(path).Select((text, index) => (Number: index + 1, Text: text))
        select (Path.GetFileName(path), line.Number, line.Text);
}
