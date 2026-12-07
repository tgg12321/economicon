// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in mod's own benchmark scenario (testmods/TestMod), handed to <c>econ bench</c> in-process the
/// way the workshop's tick is handed to <c>econ diag</c> today: it is in both reports with its own numbers
/// and is judged against its own baseline. The verb is handed a fake clock, a machine of its own and a
/// baseline file in a temporary folder (work/m1-measurement/questions.md, A4).
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class TestModBenchTests
{
    private const int ScenarioFailed = 1;

    private const string FileName = "baselines.jsonl";

    private const string Workshop = "testmod:workshop";

    // A second scenario in the mod's own suite, standing in for one a mod with two would have: its numbers
    // are all 50,000 ns, so nothing of it can be mistaken for the workshop's.
    private const string Other = "testmod:other";

    // Every tick of the workshop costs three readings of the fake clock, which is a microsecond later at
    // each: the measurement reads it before the tick, the tick's zone reads it opening and closing
    // (TestModTests), and the measurement reads it after. So all three times of the pass are 3,000 ns.
    private const long TickNanoseconds = 3_000;

    private static readonly ScenarioBaseline OthersBaseline = new(50_000, 50_000, 50_000);

    // The size of the mod's pass, and the budget it hands in with it.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 1_000;

    private static readonly TickBudget ItsOwnBudget = new(
        Median: TimeSpan.FromMicroseconds(100),
        Percentile99: TimeSpan.FromMicroseconds(200),
        Maximum: TimeSpan.FromMilliseconds(1));

    [Test]
    public void Scenario_TheModsOwn_IsTestmodWorkshopAtItsOwnSizeWithItsOwnBudget()
    {
        using var mod = new WorkshopBenchmark();

        var scenario = mod.Scenario();

        Assert.That(scenario.Name, Is.EqualTo(Workshop));
        Assert.That(scenario.WarmUpTicks, Is.EqualTo(WarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(MeasuredTicks));

        // The budget travels with the scenario the mod declared, so the verb holds none of its own (goal.md,
        // *Moddability*: "Budgets are handed in by whoever adds the scenario, not fixed inside the verb").
        Assert.That(scenario.Budget, Is.EqualTo(ItsOwnBudget));
        Assert.That(mod.TicksRun, Is.Zero);
    }

    [Test]
    public void Bench_TheModsSuite_ReportsItsScenarioWithItsOwnNumbers_AndExitsZero()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, Workshop, new ScenarioBaseline(TickNanoseconds, TickNanoseconds, TickNanoseconds));
        using var mod = new WorkshopBenchmark();

        var run = TestBench.Run(["bench", "testmod", "--baselines", path], _ => [mod.Scenario()]);

        string[] report =
        [
            "econ bench testmod on Fake CPU 1 GHz, x64, linux, 4 logical processors",
            $"processors this run may use: {TestBench.AllowedProcessors}",
            $"baselines: {path}",
            "the stored baseline is information: a difference from it does not fail the run, and "
            + "--against <commit> is how a slowdown is judged.",
            "",
            $"ok      {Workshop}: median {TickNanoseconds} ns, 99th percentile {TickNanoseconds} ns, "
            + $"maximum {TickNanoseconds} ns, hitches 0, bytes 0",
            $"        {Workshop}: the median of {TickNanoseconds} ns is +0.0 % against its baseline of "
            + $"{TickNanoseconds} ns.",
            $"        {Workshop}: the 99th percentile of {TickNanoseconds} ns is +0.0 % against its baseline "
            + $"of {TickNanoseconds} ns.",
            "",
            "1 scenario: 1 passed, 0 failed.",
            "",
        ];
        Assert.That(run.Error, Is.Empty);
        Assert.That(run.Output, Is.EqualTo(string.Join(Environment.NewLine, report)));

        // The one zone of every tick, warm-up and measured: the pass ran the workshop's tick and nothing else.
        Assert.That(mod.TicksRun, Is.EqualTo(WarmUpTicks + MeasuredTicks));
        Assert.That(run.ExitCode, Is.Zero);
    }

    [Test]
    public void BenchJson_TheModsSuite_PutsItsScenarioInTheObjectWithItsOwnNumbersAndBaseline()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, Workshop, new ScenarioBaseline(TickNanoseconds, TickNanoseconds, TickNanoseconds));

        using var mod = new WorkshopBenchmark();

        var run = TestBench.Run(["bench", "testmod", "--json", "--baselines", path], _ => [mod.Scenario()]);

        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios").EnumerateArray().Single();
        Assert.Multiple(() =>
        {
            Assert.That(report.RootElement.GetProperty("suite").GetString(), Is.EqualTo("testmod"));
            Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(Workshop));
            Assert.That(scenario.GetProperty("passes").GetBoolean(), Is.True);
            Assert.That(scenario.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(TickNanoseconds));
            Assert.That(scenario.GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(TickNanoseconds));
            Assert.That(scenario.GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(TickNanoseconds));
            Assert.That(scenario.GetProperty("hitches").GetInt32(), Is.Zero);
            Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
            Assert.That(
                scenario.GetProperty("baseline").GetProperty("medianNanoseconds").GetInt64(),
                Is.EqualTo(TickNanoseconds));
        });
        Assert.That(run.ExitCode, Is.Zero);
    }

    [Test]
    public void Bench_TheModsScenarioWithNoBaselineOfItsOwn_SaysItsBaselineIsMissing_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        // A baseline of the other scenario of the mod's suite, and none of the workshop's: a lookup that
        // read the machine alone would find this one.
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, Other, OthersBaseline);

        using var mod = new WorkshopBenchmark();

        var run = TestBench.Run(
            ["bench", "testmod", "--baselines", path],
            clock => [mod.Scenario(), TestBench.FiftyMicrosecondTicks(clock, Other)]);

        Assert.That(run.Error, Is.Empty);
        Assert.That(
            run.Output,
            Does.Contain($"FAILED  {Workshop}: median {TickNanoseconds} ns,")
                .And.Contain($"{Workshop}: the baseline for this machine is missing,")
                .And.Contain($"ok      {Other}: median 50000 ns,"));
        Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
    }

    // Changed by this goal's fourth *Done when* item: a mod's scenario is no longer failed by a difference
    // from its stored baseline either, and says the difference instead.
    [Test]
    public void Bench_TheModsScenarioAgainstABaselineOfHalfItsMedian_SaysTheDifference_AndBothPass()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        var halfTheMedian = TickNanoseconds / 2;
        baselines.Record(
            TestBench.Machine, Workshop, new ScenarioBaseline(halfTheMedian, TickNanoseconds, TickNanoseconds));
        baselines.Record(TestBench.Machine, Other, OthersBaseline);

        using var mod = new WorkshopBenchmark();

        // The other scenario first, so the workshop's is judged against the entry of its own name and not
        // against the one before it.
        var run = TestBench.Run(
            ["bench", "testmod", "--baselines", path],
            clock => [TestBench.FiftyMicrosecondTicks(clock, Other), mod.Scenario()]);

        Assert.That(run.Error, Is.Empty);
        Assert.That(
            run.Output,
            Does.Contain($"ok      {Other}: median 50000 ns,")
                .And.Contain($"ok      {Workshop}: median {TickNanoseconds} ns,")
                .And.Contain(
                    $"{Workshop}: the median of {TickNanoseconds} ns is +100.0 % against its baseline of "
                    + $"{halfTheMedian} ns, more than the 10 % tolerance.")
                .And.Contain("2 scenarios: 2 passed, 0 failed."));
        Assert.That(run.ExitCode, Is.Zero);
    }
}
