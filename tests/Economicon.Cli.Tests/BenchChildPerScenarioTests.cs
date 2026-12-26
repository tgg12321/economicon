// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// Which process a scenario of a suite is measured in: a run that selects exactly one measures it where it
/// was started, because that run is what a child is, and a run that is handed no way to start a child - a
/// scenario handed in by code, which no child would know the name of - measures every scenario there too
/// (goal.md, <c>Done when</c>, items 1 and 2). That a suite of several really is measured one child per
/// scenario is read off real children in <c>BenchChildPerScenarioProcessTests</c>.
/// </summary>
// Measured allocations need the same isolation as the other command tests, even with a fake clock.
[NonParallelizable]
internal sealed class BenchChildPerScenarioTests
{
    private const string FileName = "baselines.jsonl";

    private static readonly string[] BothScenarios = ["test:one", "test:two"];

    private static readonly long[] FiftyThousandEach = [50_000L, 50_000L];

    /// <summary>
    /// A launch no machine can start: the program is not on any path, so a child started from it would throw
    /// before it measured anything. Every number a run handed this launch reports was therefore measured in
    /// the process the run was started in.
    /// </summary>
    private static readonly EconLaunch NoChildCanStart =
        new("econ-that-is-on-no-machine-4b1e7a", []);

    [TestCase("--only", "test:two")]
    [TestCase("--only", "test:one")]
    public void Run_OneScenarioSelectedOutOfASuite_MeasuresItWhereItWasStarted(string only, string name)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, name, new ScenarioBaseline(50_000, 50_000, 50_000));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = BenchCommand.Run(
            ["test", "--baselines", path, "--json", only, name],
            output,
            error,
            clock,
            TestBench.Host,
            [
                TestBench.FiftyMicrosecondTicks(clock, "test:one"),
                TestBench.FiftyMicrosecondTicks(clock, "test:two"),
            ],
            NoChildCanStart);

        Assert.That(exitCode, Is.EqualTo(0), error.ToString());
        var report = JsonSerializer.Deserialize(output.ToString(), EconJsonContext.Default.BenchReport);
        Assert.That(report!.Scenarios, Has.Count.EqualTo(1));
        Assert.That(report.Scenarios[0].Scenario, Is.EqualTo(name));
        Assert.That(report.Scenarios[0].MedianNanoseconds, Is.EqualTo(50_000));
        Assert.That(report.Scenarios[0].Passes, Is.True);
    }

    /// <summary>
    /// A suite of several scenarios handed in by code, with no way to start a child: a mod's scenario until
    /// the mod loader exists (<see cref="VerbHost.BenchScenarios"/>) and every test of this verb. Nothing of
    /// it may reach for a process it cannot start.
    /// </summary>
    [Test]
    public void Run_ASuiteOfSeveralWithNoWayToStartAChild_MeasuresThemAllWhereItWasStarted()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, "test:two", new ScenarioBaseline(50_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = BenchCommand.Run(
            ["test", "--baselines", path, "--json"],
            output,
            error,
            clock,
            TestBench.Host,
            [
                TestBench.FiftyMicrosecondTicks(clock, "test:one"),
                TestBench.FiftyMicrosecondTicks(clock, "test:two"),
            ],
            childLaunch: null);

        Assert.That(exitCode, Is.EqualTo(0), error.ToString());
        var report = JsonSerializer.Deserialize(output.ToString(), EconJsonContext.Default.BenchReport);
        Assert.That(
            report!.Scenarios.Select(static scenario => scenario.Scenario), Is.EqualTo(BothScenarios));
        Assert.That(
            report.Scenarios.Select(static scenario => scenario.MedianNanoseconds),
            Is.EqualTo(FiftyThousandEach));
    }
}
