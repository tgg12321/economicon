// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What `econ bench` makes of a scenario that says what its tick costs over another scenario's of the same
/// pass: the three differences, reported and judged by nothing, which is how "what the diagnostics add to a
/// tick" is said (work/m1-jobs/goal.md, *Done when*, "Visible, 8 worlds"). Measured on
/// <see cref="TestBench"/>, so every number is the same on every machine.
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class BenchAddedCostTests
{
    private const string FileName = "baselines.jsonl";

    private const string Without = "test:no-diagnostics";
    private const string WithIt = "test:capture-on";

    // The scenario without diagnostics measures 10 us a tick but for one of 100; the one with them measures
    // 50 us flat. So it adds 40 us to the median and to the 99th percentile, and takes 50 us off the
    // maximum: a difference is signed, because the slowest of a hundred ticks is the machine as often as it
    // is the work.
    private const long AddedToTheMedian = 40_000;
    private const long AddedToThePercentile99 = 40_000;
    private const long AddedToTheMaximum = -50_000;

    [Test]
    public void BenchJson_AScenarioThatSaysItsCostOverAnother_CarriesTheThreeDifferences()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var run = TestBench.Run(["bench", "test", "--json", "--baselines", path], Pair);

        using var report = JsonDocument.Parse(run.Output);
        var scenarios = report.RootElement.GetProperty("scenarios");
        var addedCost = scenarios[1].GetProperty("addedCost");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero);
            Assert.That(addedCost.GetProperty("overScenario").GetString(), Is.EqualTo(Without));
            Assert.That(addedCost.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(AddedToTheMedian));
            Assert.That(
                addedCost.GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(AddedToThePercentile99));
            Assert.That(addedCost.GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(AddedToTheMaximum));

            // A scenario that says nothing about what it costs over another carries none: the field is there
            // and empty, as parallel work and a median limit are.
            Assert.That(scenarios[0].GetProperty("addedCost").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Bench_AScenarioThatSaysItsCostOverAnother_PrintsTheThreeDifferencesUnderIt()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var run = TestBench.Run(["bench", "test", "--baselines", path], Pair);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero);
            Assert.That(
                run.Output,
                Does.Contain(
                    $"        {WithIt}: it adds median {AddedToTheMedian} ns, 99th percentile "
                    + $"{AddedToThePercentile99} ns, maximum {AddedToTheMaximum} ns over {Without}."));
        });
    }

    // The difference is information and no budget, so a scenario it cannot be taken for still passes: the
    // report says nothing where a median limit, which is a budget, would fail the scenario
    // (BenchParallelScenarioTests).
    [Test]
    public void BenchJson_AScenarioWhoseCostNamesAScenarioThatDidNotRunBeforeIt_CarriesNoneAndPassesAnyway()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path],
            clock => [Costing(clock), TestBench.TenMicrosecondTicksAndOneLongOne(clock, Without)]);

        using var report = JsonDocument.Parse(run.Output);
        var scenarios = report.RootElement.GetProperty("scenarios");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero);
            Assert.That(scenarios[0].GetProperty("passes").GetBoolean(), Is.True);
            Assert.That(scenarios[0].GetProperty("addedCost").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    private static string BaselinesOfBoth(BaselinesFolder folder)
    {
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, Without, new ScenarioBaseline(10_000, 10_000, 100_000));
        baselines.Record(TestBench.Machine, WithIt, new ScenarioBaseline(50_000, 50_000, 50_000));
        return path;
    }

    // The scenario without diagnostics first, as a difference needs: the other is read against its times.
    private static BenchmarkScenario[] Pair(FakeClock clock) =>
        [TestBench.TenMicrosecondTicksAndOneLongOne(clock, Without), Costing(clock)];

    // 50 microseconds a tick, as TestBench.FiftyMicrosecondTicks is, and saying what it costs over the other
    // scenario: the clock is a microsecond later at each reading, so a tick moves it on by one less than its
    // length (TestBench).
    private static BenchmarkScenario Costing(FakeClock clock) =>
        new(WithIt, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget, _ => _ => clock.Advance(49))
        {
            AddedCostOver = Without,
        };
}
