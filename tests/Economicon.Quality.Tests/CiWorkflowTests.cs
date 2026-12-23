// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Cli;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the workflow files, and the actions they share, must keep saying. A gate that is allowed to fail is worse than no gate: the run
/// goes green and nobody reads the step. The checks a workflow's own logic needs are in CompareTrailsTests.
/// </summary>
public class CiWorkflowTests
{
    // The whole of what the nightly benchmark may say after the suite: a comparison and a machine-readable
    // report, and nothing that narrows what is measured.
    private static readonly string[] NightlyBenchOptions = ["--against", "--json"];

    // The comparison waits for as many files as the script that chose the machines says, never a number of its own.
    private const string TrailsOfTheRun = "${{ needs.machines.outputs.trails }}";

    // The code pack's comparison waits for one file per machine and none from the native build, which
    // refuses a pack that carries code: that count comes from the same script.
    private const string CodeTrailsOfTheRun = "${{ needs.machines.outputs.codetrails }}";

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

    // Fingerprint files are the same bytes whether or not the sample lines were ever appended to them,
    // so the comparison has to be told to require them by name. Without that, a producing step that stopped
    // running would leave the job green having compared nothing about the pack the engine ships or about
    // that pack under the sample data mod (goal.md, "The fingerprint gate is complete").
    [Test]
    public void CheckWorkflow_HoldsTheFingerprintComparisonToBothSampleLinesOnEveryMachine()
    {
        var step = StepNamed("The content fingerprints are the same bytes");

        Assert.Multiple(() =>
        {
            Assert.That(step, Does.Contain($"-Expected {TrailsOfTheRun}"));
            Assert.That(step, Does.Contain($"-Required \"{SampleFingerprintLines.Required}\""));
        });
    }

    // The same hole again on the one line that moves when a machine reads a mod's bytes differently: a code
    // fingerprint file that never had its line appended compares equal to every other such file, and the job
    // would be green having compared nothing about the pack that carries code. The count is the machines
    // that load mod code, so the native build's missing file cannot be read as a machine that agreed
    // (work/m6-code-fingerprint/goal.md, *Done when*, "The same file gives the same fingerprint").
    [Test]
    public void CheckWorkflow_HoldsTheCodePacksComparisonToItsLineOnEveryMachineThatLoadsModCode()
    {
        var step = StepNamed("The code pack's content fingerprint is the same bytes");

        Assert.Multiple(() =>
        {
            Assert.That(step, Does.Contain($"-Expected {CodeTrailsOfTheRun}"));
            Assert.That(step, Does.Contain($"-Required \"{SampleFingerprintLines.CodePack}\""));
        });
    }

    // The native build is the one build that writes no code fingerprint, because it loads no mod code at
    // all: asking it for one would fail its job, and leaving it in the compared count would redden a run
    // over a file nobody wrote.
    [Test]
    public void Workflows_AskForTheCodePacksFingerprintOnEveryBuildButTheNativeOne()
    {
        var fingerprinted = BuildsAsked("sample-fingerprints.ps1");
        var withTheirCode = BuildsAsked("-CodeOut");

        Assert.Multiple(() =>
        {
            Assert.That(withTheirCode, Is.Not.Empty);
            Assert.That(fingerprinted, Is.SupersetOf(withTheirCode));
            Assert.That(withTheirCode, Has.None.Contains("assembly=none"), "the native build asks for none");
        });
    }

    // The same hole on the engine's own trail: trails that all lost the pack-rules section are the same
    // bytes as each other, so the comparison would be green having said nothing about the rules a pack of
    // files alone brings - the half of the trail that moves when a machine reads those rules differently.
    // Both loads are required by name, so a section that stopped being written, or only wrote the base pack's
    // line, is red (goal.md, *Done when*, "The content scenario runs as peers").
    [Test]
    public void CheckWorkflow_HoldsTheTrailComparisonToBothPackRulesLinesOnEveryMachine()
    {
        var step = StepNamed("The trails are the same bytes");

        Assert.Multiple(() =>
        {
            Assert.That(step, Does.Contain($"-Expected {TrailsOfTheRun}"));
            Assert.That(step, Does.Contain($"-Required \"{PackRulesTrail.RequiredLines}\""));
        });
    }

    // A fingerprint is one number: it says two machines read the same packs, never that either read them
    // soundly. The content check is what reads the rest of the report (no content error, the defs checked,
    // the packs in load order with their reasons, a whole fingerprint), so it has to run on every build whose
    // fingerprint is compared - the three runtime machines and the build games ship as - and with that build,
    // or a machine whose packs were never read would still send its number to the comparison
    // (goal.md, *Done when*, "Samples validated in CI").
    [Test]
    public void Workflows_ReadTheSamplePacksOnEveryBuildWhoseFingerprintIsCompared()
    {
        var fingerprinted = BuildsAsked("sample-fingerprints.ps1");
        var validated = BuildsAsked("sample-validation.ps1");

        Assert.Multiple(() =>
        {
            Assert.That(fingerprinted, Is.Not.Empty);
            Assert.That(validated, Is.EqualTo(fingerprinted));
        });
    }

    // The content loads the goal names are played as peers by the job that sweeps the shipped folder, so what
    // the job is held to is the folder it walks, both peer counts and every machine of the run (CiMachinesTests
    // says which those are). A sweep pointed at one file, or at one peer count, or a system dropped from the
    // matrix, would leave a peer that drifts there unseen while the job stayed green (goal.md, *Done when*, "The content scenario runs as peers").
    [Test]
    public void CheckWorkflow_PlaysTheShippedScenariosAsBothPeerCountsOnEverySystem()
    {
        var job = JobNamed("multi-peer");

        Assert.Multiple(() =>
        {
            Assert.That(job, Does.Contain("os: ${{ fromJSON(needs.machines.outputs.systems) }}"));
            Assert.That(job, Does.Contain("-Folder scenarios"));
            Assert.That(job, Does.Contain("-Peers 2,4"));
        });
    }

    // On Windows and Linux x64 the check job leaves the quality tests to this one. A job that went missing, or lost
    // a system, would take half the gate away from that system with every remaining job green.
    [Test]
    public void CheckWorkflow_RunsTheQualityHalfOnTheSystemsWhoseCheckJobLeavesItOut()
    {
        var check = JobNamed("check");
        var quality = JobNamed("quality");

        Assert.Multiple(() =>
        {
            Assert.That(check, Does.Contain("include: ${{ fromJSON(needs.machines.outputs.check) }}"));
            Assert.That(check, Does.Contain("uses: ./.github/actions/gate with: tests: ${{ matrix.tests }} solution: ${{ matrix.gate-solution }}"));
            Assert.That(quality, Does.Contain("os: [windows-latest, ubuntu-latest]"));
            Assert.That(quality, Does.Contain("uses: ./.github/actions/gate with: tests: Quality"));
        });
    }

    // Branches run no Mac job, so main's push and the nightly run are where a Mac-only fault is seen.
    [Test]
    public void CheckWorkflow_RunsOnEveryPush_EveryNight_AndByHand()
    {
        var triggers = WorkflowLines()
            .Where(line => string.Equals(line.File, "ci.yml", StringComparison.Ordinal))
            .Select(line => line.Text)
            .SkipWhile(text => !string.Equals(text, "on:", StringComparison.Ordinal))
            .TakeWhile(text => !string.Equals(text, "env:", StringComparison.Ordinal))
            .Select(text => text.Trim());

        Assert.That(triggers, Is.SupersetOf(["push:", "schedule:", "workflow_dispatch:"]));
    }

    // The step is the script's exit code or it is nothing: a run ending in a pipe reports the last command's
    // code, so a content error would leave the step green with the problems printed and nobody reading them.
    [Test]
    public void Workflows_PipeNothingOutOfTheContentCheck()
    {
        var piped = WorkflowLines()
            .Where(line => !line.Text.TrimStart().StartsWith('#'))
            .Where(line => line.Text.Contains("sample-validation.ps1", StringComparison.Ordinal))
            .Where(line => line.Text.Contains('|', StringComparison.Ordinal))
            .Select(line => $"{line.File}:{line.Number}: {line.Text.Trim()}")
            .ToArray();

        Assert.That(piped, Is.Empty);
    }

    /// <summary>
    /// One workflow step as one line: the step with this name and every line under it up to the next step,
    /// so a value written on a continuation line of a folded command is read as part of the command.
    /// </summary>
    private static string StepNamed(string name)
    {
        var lines = WorkflowLines().Select(line => line.Text).ToArray();
        var start = Array.FindIndex(lines, text => text.Contains($"- name: {name}", StringComparison.Ordinal));
        Assert.That(start, Is.GreaterThanOrEqualTo(0), $"a workflow step named '{name}'");

        var after = lines
            .Skip(start + 1)
            .TakeWhile(text => !text.Contains("- name:", StringComparison.Ordinal));
        return string.Join(' ', after.Prepend(lines[start]).Select(text => text.Trim()));
    }

    /// <summary>
    /// One workflow job as one line: the line that names it and every line under it up to the next job, so
    /// what the job runs on and what its steps are given are read together.
    /// </summary>
    private static string JobNamed(string name)
    {
        var lines = WorkflowLines().Select(line => line.Text).ToArray();
        var start = Array.FindIndex(lines, text => string.Equals(text, $"  {name}:", StringComparison.Ordinal));
        Assert.That(start, Is.GreaterThanOrEqualTo(0), $"a workflow job named '{name}'");

        var after = lines.Skip(start + 1).TakeWhile(text => !NamesAJob(text));
        return string.Join(' ', after.Prepend(lines[start]).Select(text => text.Trim()));
    }

    // A job's own line: two spaces of indent, a name and a colon. Anything deeper belongs to the job above.
    private static bool NamesAJob(string text) =>
        text.StartsWith("  ", StringComparison.Ordinal)
        && text.Length > 2
        && text[2] is not (' ' or '#')
        && text.EndsWith(':');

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

    /// <summary>
    /// Every build a script is asked about, as the runtime and assembly it was given, so two scripts that
    /// must be asked about the same builds can be held against each other.
    /// </summary>
    private static string[] BuildsAsked(string script) =>
    [
        .. WorkflowLines()
            .Where(line => !line.Text.TrimStart().StartsWith('#'))
            .Where(line => line.Text.Contains(script, StringComparison.Ordinal))
            .Select(line => BuildIn(line.Text))
            .OfType<string>()
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>The build one invocation names: its runtime, and the assembly in front of the verb if any.</summary>
    private static string? BuildIn(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var econ = Array.IndexOf(words, "-Econ");
        if (econ < 0 || econ + 1 >= words.Length)
        {
            return null;
        }

        var assembly = Array.IndexOf(words, "-Assembly");
        var named = assembly >= 0 && assembly + 1 < words.Length ? words[assembly + 1] : "none";
        return $"econ={words[econ + 1]} assembly={named}";
    }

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
            .EnumerateFiles(Path.Combine(Worktree.Root, ".github"), "*.yml", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
        from line in File.ReadAllLines(path).Select((text, index) => (Number: index + 1, Text: text))
        select (Path.GetFileName(path), line.Number, line.Text);
}
