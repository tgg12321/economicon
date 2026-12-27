// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// Which baseline a suite handed in by code is judged against: the row stored under the scenario and the
/// machine alone, as it was before scenarios were measured in children of their own. Such a pass shares one
/// process because no child of any build knows its scenarios' names, not because anything asked it to, so
/// marking its rows <c>beside the rest of its suite</c> would leave every row a mod recorded unreachable
/// (work/speed-test-isolation/progress.md, T11; goal.md, <c>Done when</c>, item 2).
/// </summary>
// Measured allocations need the same isolation as the other command tests, even with a fake clock.
[NonParallelizable]
internal sealed class BenchHandedInSuiteBaselineTests
{
    private const string FileName = "baselines.jsonl";

    private static readonly ScenarioBaseline FiftyMicroseconds = new(50_000, 50_000, 50_000);

    /// <summary>
    /// The committed rows of the stand-in mod's own suite, which are stored under the plain identity and are
    /// what a run of that suite has to find (<c>benchmarks/baselines.jsonl</c>).
    /// </summary>
    private static readonly string[] TheModsCommittedRows = ["testmod:pricing", "testmod:sampling"];

    [Test]
    public void Bench_TwoScenariosHandedInByCode_IsJudgedAgainstTheRowsStoredUnderThePlainIdentity()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, "test:one", FiftyMicroseconds);
        baselines.Record(TestBench.Machine, "test:two", FiftyMicroseconds);

        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path],
            static clock =>
            [
                TestBench.FiftyMicrosecondTicks(clock, "test:one"),
                TestBench.FiftyMicrosecondTicks(clock, "test:two"),
            ]);

        Assert.That(run.ExitCode, Is.Zero, run.Error);
        var report = JsonSerializer.Deserialize(run.Output, EconJsonContext.Default.BenchReport);
        Assert.Multiple(() =>
        {
            foreach (var scenario in report!.Scenarios)
            {
                Assert.That(
                    scenario.Baseline?.MedianNanoseconds,
                    Is.EqualTo(FiftyMicroseconds.MedianNanoseconds),
                    $"{scenario.Scenario} was judged against no stored row");
                Assert.That(
                    scenario.Judged!.BaselineIdentity,
                    Does.Not.Contain(BenchCommand.BesideTheRestOfItsSuite));
            }
        });
    }

    /// <summary>
    /// The other side of it: a pass that really was asked to share one process is stored and looked up under
    /// that shape, and finds nothing recorded under the plain identity. Only a parent asks for it
    /// (<see cref="BenchInOneProcess"/>), so the ask is handed to the verb here as that parent's econ reads
    /// it.
    /// </summary>
    [Test]
    public void Bench_TwoScenariosAskedToShareOneProcess_IsJudgedAgainstTheRowsStoredBesideTheRestOfItsSuite()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, "test:one", FiftyMicroseconds, TestBench.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, "test:two", FiftyMicroseconds, TestBench.BesideTheRestOfItsSuite);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = BenchCommand.Run(
            ["test", "--json", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            [
                TestBench.FiftyMicrosecondTicks(clock, "test:one"),
                TestBench.FiftyMicrosecondTicks(clock, "test:two"),
            ],
            childLaunch: null,
            askedForOneProcess: true);

        Assert.That(exitCode, Is.Zero, error.ToString());
        var report = JsonSerializer.Deserialize(output.ToString(), EconJsonContext.Default.BenchReport);
        Assert.Multiple(() =>
        {
            foreach (var scenario in report!.Scenarios)
            {
                Assert.That(
                    scenario.Baseline?.MedianNanoseconds,
                    Is.EqualTo(FiftyMicroseconds.MedianNanoseconds),
                    $"{scenario.Scenario} was judged against no stored row");
                Assert.That(
                    scenario.Judged!.BaselineIdentity,
                    Does.Contain(BenchCommand.BesideTheRestOfItsSuite));
            }
        });
    }

    /// <summary>
    /// The same read against the owner's own file: the mod's committed rows are found by a run of the mod's
    /// suite on the machine they were recorded on. Nothing of the file is written and no time is judged - the
    /// scenarios here are the rig's, under the committed rows' names - so the one thing this reads is whether
    /// the identity still finds the row.
    /// </summary>
    [Test]
    public void Bench_TheModsSuiteOnTheMachineItsRowsWereRecordedOn_FindsEveryCommittedRow()
    {
        var committed = CommittedBaselines.Entries()
            .Where(entry => TheModsCommittedRows.Contains(entry.Scenario))
            .ToList();
        Assert.That(committed, Has.Count.EqualTo(TheModsCommittedRows.Length), CommittedBaselines.Path);
        var machine = committed[0].Machine;

        using var output = new StringWriter();
        using var error = new StringWriter();
        var clock = new FakeClock(default);
        var exitCode = Program.Run(
            ["bench", "testmod", "--json", "--baselines", CommittedBaselines.Path],
            output,
            error,
            clock,
            () => new BenchmarkHost(machine, TestBench.AllowedProcessors, UnoptimisedAssembly: null),
            TestBench.FiftyMicrosecondTicks(clock, TheModsCommittedRows[0]),
            TestBench.FiftyMicrosecondTicks(clock, TheModsCommittedRows[1]));

        Assert.That(exitCode, Is.Zero, error.ToString());
        var report = JsonSerializer.Deserialize(output.ToString(), EconJsonContext.Default.BenchReport);
        Assert.Multiple(() =>
        {
            for (var row = 0; row < committed.Count; row++)
            {
                Assert.That(
                    report!.Scenarios[row].Baseline?.MedianNanoseconds,
                    Is.EqualTo(committed[row].Baseline.MedianNanoseconds),
                    $"{committed[row].Scenario} was judged against no committed row");
            }
        });
    }
}
