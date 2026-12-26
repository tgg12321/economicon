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

    // What one tick of the pricing scenario earns (WidgetPricingTests).
    private const long EarnedByTheFirstTick = 1_597_982_234;

    private static readonly ScenarioBaseline OthersBaseline = new(50_000, 50_000, 50_000);

    // The size of the mod's pass, and the budget it hands in with it.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 1_000;

    private static readonly TickBudget ItsOwnBudget = new(
        Median: TimeSpan.FromMicroseconds(100),
        Percentile99: TimeSpan.FromMicroseconds(200),
        Maximum: TimeSpan.FromMilliseconds(1));

    // The mod's second scenario, the one that prices widgets with Fixed64, DMath and the money helpers, at
    // the size and budget it hands in with it (PricingBenchmark).
    private const string Pricing = "testmod:pricing";

    private const int PricingWarmUpTicks = 5;
    private const int PricingMeasuredTicks = 101;

    private static readonly TickBudget PricingBudget = new(
        Median: TimeSpan.FromMilliseconds(2),
        Percentile99: TimeSpan.FromMilliseconds(3),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    // The pricing tick reads no clock of its own, so the measurement's own two readings are all a tick costs
    // on the fake clock, which is a microsecond later at each.
    private const long PricingTickNanoseconds = 1_000;

    // What a whole pass of the pricing scenario earns, warm-up and measured: 106 ticks of ten thousand priced
    // batches, recorded from a run and the same on every machine (WidgetPricingTests).
    private const long EarnedByAPass = 171_001_579_522;

    // The first two ticks of a pass, in the same minor units.
    private const long EarnedByTwoTicks = 3_196_239_381;

    // The mod's third scenario, the one that draws each widget's sample from a stream of its own and takes
    // its entity IDs from an allocator of its own, at the size and budget it hands in with it
    // (SamplingBenchmark).
    private const string Sampling = "testmod:sampling";

    private const int SamplingWarmUpTicks = 100;
    private const int SamplingMeasuredTicks = 1_001;

    private static readonly TickBudget SamplingBudget = new(
        Median: TimeSpan.FromMicroseconds(34),
        Percentile99: TimeSpan.FromMicroseconds(56),
        Maximum: TimeSpan.FromMicroseconds(200));

    // The sampling tick reads no clock of its own either, so the measurement's own two readings are all a
    // tick costs on the fake clock.
    private const long SamplingTickNanoseconds = 1_000;

    // The widgets a whole pass of the sampling scenario passes, warm-up and measured: 1,101 ticks of a
    // thousand samples, computed by the reference the mod's own tests pin their counts from
    // (tmp/t16/reference.py, work/m1-rng-ids/progress.md, T16).
    private const long PassedByAPass = 27_802_398;

    // The first two ticks of a pass, in the same widgets (WidgetSamplingTests).
    private const long PassedByTheFirstTick = 24_811;
    private const long PassedByTwoTicks = 50_031;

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

            // The mod's one scenario is the whole suite of this run, so the process it was measured in held
            // nothing of any other scenario (goal.md, Done when, item 2).
            $"        measured in {ScenarioReport.AProcessOfItsOwn}",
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
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, Other, OthersBaseline, TestBench.BesideTheRestOfItsSuite);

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
            TestBench.Machine, Workshop, new ScenarioBaseline(halfTheMedian, TickNanoseconds, TickNanoseconds), TestBench.BesideTheRestOfItsSuite);
        baselines.Record(TestBench.Machine, Other, OthersBaseline, TestBench.BesideTheRestOfItsSuite);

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

    [Test]
    public void Scenario_TheModsPricing_IsTestmodPricingAtItsOwnSizeWithItsOwnBudget()
    {
        var mod = new PricingBenchmark();

        var scenario = mod.Scenario();

        Assert.That(scenario.Name, Is.EqualTo(Pricing));
        Assert.That(scenario.WarmUpTicks, Is.EqualTo(PricingWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(PricingMeasuredTicks));

        // A second budget the mod hands in, different from the workshop's: the verb holds none of its own.
        Assert.That(scenario.Budget, Is.EqualTo(PricingBudget));
        Assert.That(mod.Earned, Is.Zero);
    }

    [Test]
    public void Scenario_AfterTwoOfItsTicksRan_SaysWhatTheyEarned()
    {
        var mod = new PricingBenchmark();
        var scenario = mod.Scenario();

        var tick = scenario.Start(new FakeClock(default));
        tick(0);
        tick(1);

        // What the pass produced, the way the report reads it: the money its batches earned, in minor units.
        Assert.That(scenario.Produced?.Invoke(), Is.EqualTo("3196239381"));
        Assert.That(mod.Earned, Is.EqualTo(EarnedByTwoTicks));
    }

    [Test]
    public void Scenario_StartedASecondTime_EarnsThatPassesMoneyAlone()
    {
        var mod = new PricingBenchmark();
        var scenario = mod.Scenario();

        scenario.Start(new FakeClock(default))(0);
        scenario.Start(new FakeClock(default))(0);

        // A pass of its own for every start: the money read after a pass is that pass's and not both passes'.
        Assert.That(mod.Earned, Is.EqualTo(EarnedByTheFirstTick));
    }

    [Test]
    public void Scenario_TheModsSampling_IsTestmodSamplingAtItsOwnSizeWithItsOwnBudget()
    {
        var mod = new SamplingBenchmark();

        var scenario = mod.Scenario();

        Assert.That(scenario.Name, Is.EqualTo(Sampling));
        Assert.That(scenario.WarmUpTicks, Is.EqualTo(SamplingWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(SamplingMeasuredTicks));

        // A third budget the mod hands in, different from the other two: the verb holds none of its own.
        Assert.That(scenario.Budget, Is.EqualTo(SamplingBudget));
        Assert.That(mod.Passed, Is.Zero);
    }

    [Test]
    public void Scenario_AfterTwoOfItsSamplingTicksRan_SaysWhatTheyPassed()
    {
        var mod = new SamplingBenchmark();
        var scenario = mod.Scenario();

        var tick = scenario.Start(new FakeClock(default));
        tick(0);
        tick(1);

        // What the pass produced, the way the report reads it: the widgets its samples passed.
        Assert.That(scenario.Produced?.Invoke(), Is.EqualTo("50031"));
        Assert.That(mod.Passed, Is.EqualTo(PassedByTwoTicks));
    }

    [Test]
    public void Scenario_SamplingStartedASecondTime_PassesThatPassesWidgetsAlone()
    {
        var mod = new SamplingBenchmark();
        var scenario = mod.Scenario();

        scenario.Start(new FakeClock(default))(0);
        scenario.Start(new FakeClock(default))(0);

        // A pass of its own for every start, allocator and all: the count read after a pass is that pass's
        // and not both passes'.
        Assert.That(mod.Passed, Is.EqualTo(PassedByTheFirstTick));
    }

    // Slow: a pass of this scenario is 1,101 ticks of a thousand samples, each one an entity ID taken and
    // given back and two draws from a stream derived for it. The full gate runs it in Release
    // (.claude/rules/tests.md).
    [Test]
    [Category("Slow")]
    public void Bench_TheModsSuite_ReportsItsSamplingScenarioWithItsOwnNumbers_AndExitsZero()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine,
            Sampling,
            new ScenarioBaseline(SamplingTickNanoseconds, SamplingTickNanoseconds, SamplingTickNanoseconds));
        var mod = new SamplingBenchmark();

        var run = TestBench.Run(["bench", "testmod", "--baselines", path], _ => [mod.Scenario()]);

        Assert.That(run.Error, Is.Empty);
        Assert.That(
            run.Output,
            Does.Contain(
                    $"ok      {Sampling}: median {SamplingTickNanoseconds} ns, 99th percentile "
                    + $"{SamplingTickNanoseconds} ns, maximum {SamplingTickNanoseconds} ns, hitches 0, "
                    + "bytes 0")
                .And.Contain($"        produced {PassedByAPass}")
                .And.Contain("1 scenario: 1 passed, 0 failed."));

        // Every tick of the pass drew its own samples from its own IDs: the count says so, and the tick
        // allocated nothing while doing it - the report's own "bytes 0" above.
        Assert.That(mod.Passed, Is.EqualTo(PassedByAPass));
        Assert.That(run.ExitCode, Is.Zero);
    }

    // Slow: a pass of this scenario is 106 ticks of ten thousand priced batches, which a Debug build took
    // 232 ms over on a quiet machine - a quarter of the fast tier's second, which the owner's own game beside
    // the run could eat. The full gate runs it in Release (.claude/rules/tests.md).
    [Test]
    [Category("Slow")]
    public void Bench_TheModsSuite_ReportsBothItsScenariosWithTheirOwnNumbers_AndExitsZero()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine,
            Workshop,
            new ScenarioBaseline(TickNanoseconds, TickNanoseconds, TickNanoseconds),
            TestBench.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine,
            Pricing,
            new ScenarioBaseline(PricingTickNanoseconds, PricingTickNanoseconds, PricingTickNanoseconds),
            TestBench.BesideTheRestOfItsSuite);
        var pricing = new PricingBenchmark();
        using var workshop = new WorkshopBenchmark();

        var run = TestBench.Run(
            ["bench", "testmod", "--baselines", path], _ => [pricing.Scenario(), workshop.Scenario()]);

        Assert.That(run.Error, Is.Empty);
        Assert.That(
            run.Output,
            Does.Contain(
                    $"ok      {Pricing}: median {PricingTickNanoseconds} ns, 99th percentile "
                    + $"{PricingTickNanoseconds} ns, maximum {PricingTickNanoseconds} ns, hitches 0, bytes 0")
                .And.Contain("        produced 171001579522")
                .And.Contain($"ok      {Workshop}: median {TickNanoseconds} ns,")
                .And.Contain("2 scenarios: 2 passed, 0 failed."));

        // Every tick of the pass priced its own batches: the money says so, and nothing in the loop was
        // elided while it is read here.
        Assert.That(pricing.Earned, Is.EqualTo(EarnedByAPass));
        Assert.That(run.ExitCode, Is.Zero);
    }
}
