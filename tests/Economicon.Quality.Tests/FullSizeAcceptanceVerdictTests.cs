// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The verdict of <c>.github/full-size-acceptance.ps1</c> over a results folder, run the way CI runs it. The
/// job's red is what makes the full-size proofs an acceptance result rather than a log nobody reads, so the
/// ways it could pass having proved nothing - a case whose results never arrived, a proof that ran a tenth of
/// its cases, a run that inherited the reduced entity count - are tested here on written-out results instead
/// of waiting on one CI run to show them.
/// </summary>
[Category("Slow")] // Starting pwsh takes about a second each time.
public class FullSizeAcceptanceVerdictTests
{
    private const int Accepted = 0;
    private const int Refused = 1;

    private const string Timings = "runner-timings.json";

    /// <summary>Starting pwsh takes about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>
    /// Every case of the script's table, with the proofs it must have run: the class of each proof and how
    /// many of its tests the case covers. Written out here, so a case the script drops or shrinks fails a
    /// test and does not wait on someone reading a green CI run closely.
    /// </summary>
    private static readonly (string Case, (string Class, int Tests)[] Proofs)[] Expected =
    [
        ("core-load", [("CoreLoadManyWorldsTests", 2), ("CoreLoadThreadSweepTests", 4)]),
        ("stores",
            [
                ("AutosaveLoadScenarioTests", 3), ("FullSizeAutosaveRestoreTests", 1),
                ("AutosaveLoadAllocationTests", 1), ("SnapshotQueryCostTests", 1),
            ]),
        ("save-round-trip", [("FullSizeSaveRoundTripTests", 1)]),
    ];

    [Test]
    public async Task FullSizeAcceptance_WhenEveryCaseRanItsWholeProof_ExitsZero_AndNamesEachCaseAndItsTimings()
    {
        using var folder = ScratchFolder.Create();
        WriteResults(folder);

        var judged = await JudgeAsync(folder);

        Assert.Multiple(() =>
        {
            Assert.That(judged.ExitCode, Is.EqualTo(Accepted), judged.Output);
            Assert.That(judged.StandardOutput, Does.Contain("core-load").And.Contain("save-round-trip"));
            // The timings are evidence and never a verdict (goal.md, "CI runs the full acceptance cases").
            Assert.That(judged.StandardOutput, Does.Contain("no budget is judged"));
        });
    }

    [Test]
    public async Task FullSizeAcceptance_WhenACasesResultsNeverArrived_ExitsRed_AndNamesThatCase()
    {
        using var folder = ScratchFolder.Create();
        WriteResults(folder);
        File.Delete(folder.PathOf("stores.trx"));

        var judged = await JudgeAsync(folder);

        Assert.Multiple(() =>
        {
            Assert.That(judged.ExitCode, Is.EqualTo(Refused));
            Assert.That(judged.Output, Does.Contain("stores").And.Contain("no results"));
        });
    }

    [Test]
    public async Task FullSizeAcceptance_WhenTheTimingsNeverArrived_ExitsRed_AndNamesThatFile()
    {
        using var folder = ScratchFolder.Create();
        WriteResults(folder);
        File.Delete(folder.PathOf(Timings));

        var judged = await JudgeAsync(folder);

        Assert.Multiple(() =>
        {
            Assert.That(judged.ExitCode, Is.EqualTo(Refused));
            Assert.That(judged.Output, Does.Contain(Timings));
        });
    }

    [Test]
    public async Task FullSizeAcceptance_WhenAProofFailed_ExitsRed_AndNamesTheTest()
    {
        using var folder = ScratchFolder.Create();
        WriteResults(folder, failing: "CoreLoadThreadSweepTests");

        var judged = await JudgeAsync(folder);

        Assert.Multiple(() =>
        {
            Assert.That(judged.ExitCode, Is.EqualTo(Refused));
            Assert.That(judged.Output, Does.Contain("CoreLoadThreadSweepTests").And.Contain("Failed"));
        });
    }

    // What the goal's "preserves required tick, seed, peer, thread and fuzz counts" is lost to without this:
    // a sweep that runs one thread count instead of four leaves the same green tick as the whole sweep.
    [Test]
    public async Task FullSizeAcceptance_WhenAProofRanFewerOfItsCasesThanItMust_ExitsRed_AndNamesBothCounts()
    {
        using var folder = ScratchFolder.Create();
        WriteResults(folder, shortOf: "CoreLoadThreadSweepTests");

        var judged = await JudgeAsync(folder);

        Assert.Multiple(() =>
        {
            Assert.That(judged.ExitCode, Is.EqualTo(Refused));
            Assert.That(judged.Output, Does.Contain("CoreLoadThreadSweepTests").And.Contain("3").And.Contain("4"));
        });
    }

    /// <summary>
    /// Judging is reading the results that were written, so it answers the same wherever it runs - including
    /// the three-platform gate jobs, which keep the reduced entity count set for themselves.
    /// </summary>
    [Test]
    public async Task FullSizeAcceptance_WhenJudgingWhereTheCountIsReduced_StillReadsTheWrittenResults()
    {
        using var folder = ScratchFolder.Create();
        WriteResults(folder);

        var judged = await RunWhereTheCountIsReducedAsync(folder, "-JudgeOnly");

        Assert.That(judged.ExitCode, Is.EqualTo(Accepted), judged.Output);
    }

    /// <summary>
    /// The reduced entity count is set for the whole workflow, so a job that failed to undo it would run the
    /// full-size proofs at a tenth of the size and pass. The script refuses to be that job: it names the
    /// variable instead of running a single case.
    /// </summary>
    [Test]
    public async Task FullSizeAcceptance_WhenItWouldRunTheCasesWhereTheCountIsReduced_ExitsRed_AndNamesIt()
    {
        using var folder = ScratchFolder.Create();

        var judged = await RunWhereTheCountIsReducedAsync(folder, string.Empty);

        Assert.Multiple(() =>
        {
            Assert.That(judged.ExitCode, Is.EqualTo(Refused));
            Assert.That(judged.Output, Does.Contain("ECONOMICON_CI_ENTITIES").And.Contain("10000"));
        });
    }

    /// <summary>A results folder as a passing run leaves it, with one proof spoiled as asked.</summary>
    private static void WriteResults(ScratchFolder folder, string? failing = null, string? shortOf = null)
    {
        var timings = Expected.Select(each => Invariant($"{{ \"case\": \"{each.Case}\", \"seconds\": 1.5 }}"));
        folder.Write(Timings, "{ \"cases\": [ " + string.Join(", ", timings) + " ] }");

        foreach (var (name, proofs) in Expected)
        {
            folder.Write($"{name}.trx", Trx(proofs.SelectMany(proof => TestsOf(proof, failing, shortOf))));
        }
    }

    private static IEnumerable<(string Class, string Name, string Outcome)> TestsOf(
        (string Class, int Tests) proof, string? failing, string? shortOf)
    {
        var tests = string.Equals(proof.Class, shortOf, StringComparison.Ordinal) ? proof.Tests - 1 : proof.Tests;
        for (var at = 0; at < tests; at++)
        {
            var outcome = string.Equals(proof.Class, failing, StringComparison.Ordinal) && at == 0 ? "Failed" : "Passed";
            yield return (proof.Class, Invariant($"{proof.Class}Proof{at}"), outcome);
        }
    }

    /// <summary>The results as the test logger writes them, cut down to what the verdict reads.</summary>
    private static string Trx(IEnumerable<(string Class, string Name, string Outcome)> tests)
    {
        var results = new StringBuilder();
        var definitions = new StringBuilder();
        var at = 0;
        foreach (var (owner, name, outcome) in tests)
        {
            results.AppendLine(Invariant(
                $"<UnitTestResult testId='{at}' testName='{name}' outcome='{outcome}' duration='00:00:01.25' />"));
            definitions.AppendLine(Invariant(
                $"<UnitTest id='{at}'><TestMethod className='Economicon.Tests.{owner}' name='{name}' /></UnitTest>"));
            at++;
        }

        return "<?xml version='1.0' encoding='utf-8'?>"
            + "<TestRun xmlns='http://microsoft.com/schemas/VisualStudio/TeamTest/2010'>"
            + Invariant($"<Results>{results}</Results><TestDefinitions>{definitions}</TestDefinitions></TestRun>");
    }

    /// <summary>Runs the script with the reduced entity count set, as every gate job has it set.</summary>
    private static Task<CommandResult> RunWhereTheCountIsReducedAsync(ScratchFolder folder, string mode)
    {
        var script = Invariant($"./.github/full-size-acceptance.ps1 -Results '{folder.Root}' {mode}");
        var command = "$env:ECONOMICON_CI_ENTITIES = '10000'; " + script;

        return Command.RunAsync(Worktree.Root, RunTimeout, "pwsh", "-NoProfile", "-Command", command);
    }

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    private static Task<CommandResult> JudgeAsync(ScratchFolder folder) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            "-NoProfile",
            "-File",
            Path.Combine(Worktree.Root, ".github", "full-size-acceptance.ps1"),
            "-Results",
            folder.Root,
            "-JudgeOnly");
}
