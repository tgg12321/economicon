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

    // The comparisons only a build that loads mod code takes part in - the code pack's fingerprint and the
    // sample mod's trail - wait for one file per machine and none from the native build, which refuses a
    // pack that carries code: that count comes from the same script.
    private const string CodeTrailsOfTheRun = "${{ needs.machines.outputs.codetrails }}";

    // What a line has to say to be sending a package somewhere, rather than producing one: the command that
    // uploads to a feed, and the key such a feed needs. A pack and an upload say none of them.
    private static readonly string[] SendingAPackageToAFeed = ["nuget push", "--api-key", "NUGET_API_KEY"];

    [Test]
    public void Workflows_LetNoStepOrJobFailWithoutFailingTheRun()
    {
        var allowedToFail = CiWorkflow.Lines()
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
        var recording = CiWorkflow.Lines()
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
        var naming = CiWorkflow.Lines()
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
        var invocations = CiWorkflow.Lines()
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

    // The sample C# mod is the one pack of this repository a machine builds for itself, so it is the one
    // whose build has to work on each of them: the job copies the committed sample out of the checkout,
    // restores it from the packages the pack job made, builds it there and plays its scenario. A job that
    // lost a system, or stopped reading the packed packages and compiled against the checkout instead, would
    // leave a mod that does not build on that system - or does not build from the package at all - with
    // every other job green (goal.md, *Done when*, "the same state hash ... on all three systems in CI").
    [Test]
    public void CheckWorkflow_BuildsTheSampleModFromThePackedPackagesOnEverySystem()
    {
        var job = JobNamed("sample-mod");

        Assert.Multiple(() =>
        {
            Assert.That(job, Does.Contain("needs: [machines, packages]"));
            Assert.That(job, Does.Contain("include: ${{ fromJSON(needs.machines.outputs.check) }}"));
            Assert.That(job, Does.Contain("sample-mod-trail.ps1"));
            Assert.That(job, Does.Contain("name: samplemod-${{ matrix.trail }}"));
        });
    }

    // The same hole the sample and code-pack lines have: a trail file that never had its lines written
    // compares equal to every other such file, so the comparison has to be told both names. The count is one
    // file per machine of the run and none from the native build, which loads no mod code at all.
    [Test]
    public void CheckWorkflow_HoldsTheSampleModsComparisonToItsLinesOnEveryMachine()
    {
        var step = StepNamed("The sample mod's trail is the same bytes");

        Assert.Multiple(() =>
        {
            Assert.That(step, Does.Contain($"-Expected {CodeTrailsOfTheRun}"));
            Assert.That(step, Does.Contain($"-Required \"{SampleModTrailLines.Required}\""));
            Assert.That(JobNamed("compare-trails"), Does.Contain("sample-mod"));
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
            Assert.That(JobNamed("check-part"), Does.Contain("include: ${{ fromJSON(needs.machines.outputs.parts) }}"));
            Assert.That(JobNamed("check-part"), Does.Contain("tests: Engine solution: ${{ matrix.gate-solution }}"));
            Assert.That(quality, Does.Contain("os: [windows-latest, ubuntu-latest]"));
            Assert.That(quality, Does.Contain("uses: ./.github/actions/gate with: tests: Quality"));
        });
    }

    // A finished goal's pull request is the only full run its branch gets, so losing that trigger would merge work
    // nothing checked; a push trigger wider than main brings back the runs nobody waits for. Pull requests run no
    // Mac job, and neither does main's push, so the nightly run is where a Mac-only fault is seen.
    [Test]
    public void CheckWorkflow_RunsOnEveryPullRequest_EveryPushToMain_EveryNight_AndByHand()
    {
        var triggers = CiWorkflow.Lines()
            .Where(line => string.Equals(line.File, "ci.yml", StringComparison.Ordinal))
            .Select(line => line.Text)
            .SkipWhile(text => !string.Equals(text, "on:", StringComparison.Ordinal))
            .Skip(1)
            .TakeWhile(text => text.Length == 0 || text[0] is ' ' or '#')
            .Where(text => !text.TrimStart().StartsWith('#'))
            .Select(text => text.Trim());

        Assert.That(
            string.Join(' ', triggers).Trim(),
            Is.EqualTo("push: branches: [main] pull_request: schedule: - cron: '40 7 * * *' workflow_dispatch:"));
    }

    // The step is the script's exit code or it is nothing: a run ending in a pipe reports the last command's
    // code, so a content error would leave the step green with the problems printed and nobody reading them.
    [Test]
    public void Workflows_PipeNothingOutOfTheContentCheck()
    {
        var piped = CiWorkflow.Lines()
            .Where(line => !line.Text.TrimStart().StartsWith('#'))
            .Where(line => line.Text.Contains("sample-validation.ps1", StringComparison.Ordinal))
            .Where(line => line.Text.Contains('|', StringComparison.Ordinal))
            .Select(line => $"{line.File}:{line.Number}: {line.Text.Trim()}")
            .ToArray();

        Assert.That(piped, Is.Empty);
    }

    // A modder installs packages, and the packages of a push are the ones nobody has to build the engine to
    // get: the next goal's loader, the owner, anyone trying the SDK. The run packs the solution and uploads
    // the result as a download whose absence is an error, so a pack that stopped producing packages cannot
    // leave a green run with an empty download (work/m6-mod-sdk/goal.md, *Done when*).
    [Test]
    public void CheckWorkflow_PacksThePackagesOnEveryPush_AndUploadsThemAsADownload()
    {
        var job = JobNamed("packages");

        Assert.Multiple(() =>
        {
            Assert.That(job, Does.Contain("dotnet pack Economicon.slnx"));
            Assert.That(job, Does.Contain("uses: actions/upload-artifact@v7"));
            Assert.That(job, Does.Contain("if-no-files-found: error"));
        });
    }

    // Whether the engine is published at all, and where, is the owner's (work/m6-mod-sdk/goal.md, *Out*). A
    // download expires with its run and can be deleted; a version pushed to a feed is there for good, so no
    // workflow may hold the command or the key that would send one.
    [Test]
    public void Workflows_SendNoPackageToAnyFeed()
    {
        var publishing = CiWorkflow.Lines()
            // A comment is prose and runs nothing: the packages job says in one why it only uploads.
            .Where(line => !line.Text.TrimStart().StartsWith('#'))
            .Where(line => SendingAPackageToAFeed.Any(words => line.Text.Contains(words, StringComparison.Ordinal)))
            .Select(line => $"{line.File}:{line.Number}: {line.Text.Trim()}")
            .ToArray();

        Assert.That(publishing, Is.Empty);
    }

    /// <summary>The step with this name, failing the test with its name where the workflows hold no such step.</summary>
    private static string StepNamed(string name)
    {
        var step = CiWorkflow.StepNamed(name);
        Assert.That(step, Is.Not.Null, $"a workflow step named '{name}'");
        return step;
    }

    /// <summary>The job with this name, failing the test with its name where the workflows hold no such job.</summary>
    private static string JobNamed(string name)
    {
        var job = CiWorkflow.JobNamed(name);
        Assert.That(job, Is.Not.Null, $"a workflow job named '{name}'");
        return job;
    }

    /// <summary>
    /// Every fingerprint file a command writes, by name, so two commands that must write the same files can
    /// be held against each other.
    /// </summary>
    private static string[] FingerprintFilesWrittenBy(string command) =>
    [
        .. CiWorkflow.Lines()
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
        .. CiWorkflow.Lines()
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
}
