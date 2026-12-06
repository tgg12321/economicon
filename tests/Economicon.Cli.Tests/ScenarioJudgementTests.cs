// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What `econ bench` makes of a scenario's measured ticks: its own budget, zero bytes, and the regression
/// budget against the baseline stored for this machine.
/// </summary>
public class ScenarioJudgementTests
{
    // `diag-load`'s budget (goal.md, *Performance*), the shape every scenario's budget has.
    private static readonly BenchmarkScenario Scenario = new(
        "economicon:diag-load",
        warmUpTicks: 100,
        measuredTicks: 10_000,
        new TickBudget(
            Median: TimeSpan.FromMicroseconds(200),
            Percentile99: TimeSpan.FromMicroseconds(400),
            Maximum: TimeSpan.FromMicroseconds(2_000)),
        static _ => static _ => { });

    // The numbers T1 measured on the owner's PC, well inside that budget.
    private static readonly ScenarioMeasurement Measured = new(
        MedianNanoseconds: 54_600,
        Percentile99Nanoseconds: 139_500,
        MaximumNanoseconds: 532_000,
        Hitches: 0,
        AllocatedBytes: 0);

    // A baseline whose median and 99th percentile leave room for the regression cases: a tenth over the
    // median is 110,000 ns and a quarter over the 99th percentile 250,000 ns, both inside the budget.
    private static readonly ScenarioBaseline Baseline = new(100_000, 200_000, 532_000);

    [TestCase(54_600, 139_500, 532_000, TestName = "{m}(well inside it)")]
    [TestCase(200_000, 400_000, 2_000_000, TestName = "{m}(exactly at it)")]
    public void Of_TimesWithinTheScenariosBudgetAndItsBaselineAndNoByteAllocated_Passes(
        long median, long percentile99, long maximum)
    {
        var measurement = Measured with
        {
            MedianNanoseconds = median,
            Percentile99Nanoseconds = percentile99,
            MaximumNanoseconds = maximum,
        };

        var judgement = ScenarioJudgement.Of(
            Scenario, measurement, new ScenarioBaseline(median, percentile99, maximum));

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.Passes, Is.True);
    }

    [TestCase(250_000, 139_500, 532_000, "median", TestName = "{m}(the median)")]
    [TestCase(54_600, 400_001, 532_000, "99th percentile", TestName = "{m}(the 99th percentile)")]
    [TestCase(54_600, 139_500, 2_000_001, "maximum", TestName = "{m}(the maximum)")]
    public void Of_ATimeOverTheScenariosBudget_FailsNamingTheScenarioAndTheTime(
        long median, long percentile99, long maximum, string time)
    {
        var measurement = Measured with
        {
            MedianNanoseconds = median,
            Percentile99Nanoseconds = percentile99,
            MaximumNanoseconds = maximum,
        };

        // The baseline holds the measured numbers, so only the budget is broken.
        var judgement = ScenarioJudgement.Of(
            Scenario, measurement, new ScenarioBaseline(median, percentile99, maximum));

        Assert.That(judgement.Passes, Is.False);
        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(judgement.Failures[0], Does.Contain(Scenario.Name).And.Contains(time).And.Contains("budget"));
    }

    // Allocation is exact: zero bytes, no tolerance (goal.md, *Decisions already made*).
    [Test]
    public void Of_TicksThatAllocated_FailsNamingTheScenarioAndTheBytes()
    {
        var measurement = Measured with { AllocatedBytes = 24 };

        var judgement = ScenarioJudgement.Of(Scenario, measurement, new ScenarioBaseline(54_600, 139_500, 532_000));

        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(judgement.Failures[0], Does.Contain(Scenario.Name).And.Contains("24").And.Contains("bytes"));
    }

    [TestCase(110_001, 139_500, "median", TestName = "{m}(the median, more than a tenth over)")]
    [TestCase(54_600, 250_001, "99th percentile", TestName = "{m}(the 99th percentile, more than a quarter over)")]
    public void Of_ATimeOverTheRegressionBudgetOfItsBaseline_FailsNamingTheScenarioAndTheTime(
        long median, long percentile99, string time)
    {
        var measurement = Measured with { MedianNanoseconds = median, Percentile99Nanoseconds = percentile99 };

        var judgement = ScenarioJudgement.Of(Scenario, measurement, Baseline);

        Assert.That(judgement.Passes, Is.False);
        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(judgement.Failures[0], Does.Contain(Scenario.Name).And.Contains(time).And.Contains("baseline"));
    }

    [TestCase(110_000, 139_500, TestName = "{m}(the median, exactly a tenth over)")]
    [TestCase(54_600, 250_000, TestName = "{m}(the 99th percentile, exactly a quarter over)")]
    public void Of_ATimeExactlyAtTheRegressionBudgetOfItsBaseline_Passes(long median, long percentile99)
    {
        var measurement = Measured with { MedianNanoseconds = median, Percentile99Nanoseconds = percentile99 };

        var judgement = ScenarioJudgement.Of(Scenario, measurement, Baseline);

        Assert.That(judgement.Failures, Is.Empty);
    }

    // The maximum swung between 487 and 992 µs on unchanged code in M0, so it is held to the scenario's own
    // budget and not to the baseline (goal.md, *Performance*).
    [Test]
    public void Of_AMaximumFarOverItsBaselineButWithinTheScenariosBudget_Passes()
    {
        var measurement = Measured with { MaximumNanoseconds = 1_999_999 };

        var judgement = ScenarioJudgement.Of(Scenario, measurement, new ScenarioBaseline(54_600, 139_500, 100_000));

        Assert.That(judgement.Failures, Is.Empty);
    }

    [Test]
    public void Of_NoBaselineForThisMachine_FailsAsBaselineMissingAndKeepsItsNumbers()
    {
        var judgement = ScenarioJudgement.Of(Scenario, Measured, baseline: null);

        Assert.That(judgement.Passes, Is.False);
        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(
            judgement.Failures[0], Does.Contain(Scenario.Name).And.Contains("baseline").And.Contains("missing"));
        Assert.That(judgement.Measurement, Is.EqualTo(Measured));
        Assert.That(judgement.Baseline, Is.Null);
    }

    // Every judgement is made, so the report says all that was wrong and not only the first thing.
    [Test]
    public void Of_ATimeOverItsBudgetAndBytesAllocated_NamesBoth()
    {
        var measurement = Measured with { MedianNanoseconds = 250_000, AllocatedBytes = 24 };

        var judgement = ScenarioJudgement.Of(Scenario, measurement, new ScenarioBaseline(250_000, 139_500, 532_000));

        Assert.That(judgement.Failures, Has.Exactly(2).Items);
        Assert.That(judgement.Failures, Has.One.Contains("median").And.One.Contains("bytes"));
    }
}
