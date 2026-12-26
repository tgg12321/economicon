// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What each scenario of a report says about the process it was measured in, in the text report and in the
/// JSON one (goal.md, <c>Done when</c>, item 2: the report says which way it was measured). A reader comparing
/// two rows needs it: a scenario that shared its process with the rest of its suite carries whatever the
/// scenarios before it left in the runtime, and one measured in a process of its own carries nothing.
/// </summary>
// Measured allocations need the same isolation as the other command tests, even with a fake clock.
[NonParallelizable]
internal sealed class BenchMeasuredInTests
{
    private const string FileName = "baselines.jsonl";

    private static readonly string[] WithTheRestOfItsSuiteTwice =
        [ScenarioReport.WithTheRestOfItsSuite, ScenarioReport.WithTheRestOfItsSuite];

    /// <summary>
    /// A suite of several scenarios handed in by code, which is measured in the process it was started in
    /// (<see cref="BenchChildPerScenarioTests"/>): every row says so, and says it of itself rather than once
    /// for the run, so a row read out of the report on its own still says it.
    /// </summary>
    [Test]
    public void Bench_ASuiteOfSeveralMeasuredInOneProcess_SaysEachScenarioSharedItWithTheRest()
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

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], TwoScenarios);
        var asText = TestBench.Run(["bench", "test", "--baselines", path], TwoScenarios);

        Assert.That(asJson.ExitCode, Is.Zero, asJson.Error);
        var report = JsonSerializer.Deserialize(asJson.Output, EconJsonContext.Default.BenchReport);
        Assert.That(
            report!.Scenarios.Select(static scenario => scenario.MeasuredIn),
            Is.EqualTo(WithTheRestOfItsSuiteTwice));
        Assert.That(
            Lines(asText.Output, $"measured in {ScenarioReport.WithTheRestOfItsSuite}"), Is.EqualTo(2));
    }

    /// <summary>
    /// The run a child of a suite run is: exactly one scenario selected, measured where it was started, which
    /// is a process holding nothing of any other scenario. A child's report is kept as the child wrote it, so
    /// this is also what every row of a suite run measured one child per scenario says.
    /// </summary>
    [Test]
    public void Bench_OneScenarioSelectedOutOfASuite_SaysItWasMeasuredInAProcessOfItsOwn()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));

        var asJson = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path, "--only", "test:one"], TwoScenarios);
        var asText = TestBench.Run(
            ["bench", "test", "--baselines", path, "--only", "test:one"], TwoScenarios);

        Assert.That(asJson.ExitCode, Is.Zero, asJson.Error);
        var report = JsonSerializer.Deserialize(asJson.Output, EconJsonContext.Default.BenchReport);
        Assert.That(report!.Scenarios, Has.Count.EqualTo(1));
        Assert.That(report.Scenarios[0].MeasuredIn, Is.EqualTo(ScenarioReport.AProcessOfItsOwn));
        Assert.That(
            Lines(asText.Output, $"measured in {ScenarioReport.AProcessOfItsOwn}"), Is.EqualTo(1));
    }

    private static int Lines(string report, string saying) =>
        report.Split(Environment.NewLine).Count(line => string.Equals(line.Trim(), saying, StringComparison.Ordinal));

    private static BenchmarkScenario[] TwoScenarios(FakeClock clock) =>
    [
        TestBench.FiftyMicrosecondTicks(clock, "test:one"),
        TestBench.FiftyMicrosecondTicks(clock, "test:two"),
    ];
}
