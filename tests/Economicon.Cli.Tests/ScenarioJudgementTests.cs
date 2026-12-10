// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What `econ bench` makes of a scenario's measured ticks: its own budget, zero bytes, and what the baseline
/// stored for this machine says about the same times, which is information and never a failure.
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

    // A baseline whose median and 99th percentile leave room either side of both tolerances: a tenth over the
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

    // Loading is the one kind of work econ bench measures that may allocate: it runs as a background job and
    // not in a tick (docs/design, section 4.2), so the scenario says so and the zero-byte rule says nothing
    // about it. Its bytes are still reported, which is the whole of what a reader gets about them.
    [Test]
    public void Of_TicksOfAScenarioThatMayAllocate_PassesAndStillReportsTheBytes()
    {
        var loads = new BenchmarkScenario(
            "economicon:pack-order",
            warmUpTicks: 1,
            measuredTicks: 5,
            Scenario.Budget,
            static _ => static _ => { })
        {
            MayAllocate = true,
        };
        var measurement = Measured with { AllocatedBytes = 4_000_000 };

        var judgement = ScenarioJudgement.Of(loads, measurement, Baseline);

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.Passes, Is.True);
        Assert.That(judgement.Measurement.AllocatedBytes, Is.EqualTo(4_000_000));
    }

    // The stored baseline is information and not a verdict: a difference beyond the tolerance says so in the
    // report and leaves the run passing (goal.md, *Done when*, item 4). --against <commit> is what judges a
    // slowdown.
    [TestCase(
        130_000,
        139_500,
        "economicon:diag-load: the median of 130000 ns is +30.0 % against its baseline of 100000 ns, more than "
            + "the 10 % tolerance.",
        TestName = "{m}(the median, a third over)")]
    [TestCase(
        54_600,
        300_000,
        "economicon:diag-load: the 99th percentile of 300000 ns is +50.0 % against its baseline of 200000 ns, "
            + "more than the 25 % tolerance.",
        TestName = "{m}(the 99th percentile, half over)")]
    [TestCase(
        110_001,
        139_500,
        "economicon:diag-load: the median of 110001 ns is +10.0 % against its baseline of 100000 ns, more "
            + "than the 10 % tolerance.",
        TestName = "{m}(the median, a nanosecond past a tenth over)")]
    [TestCase(
        54_600,
        250_001,
        "economicon:diag-load: the 99th percentile of 250001 ns is +25.0 % against its baseline of 200000 ns, "
            + "more than the 25 % tolerance.",
        TestName = "{m}(the 99th percentile, a nanosecond past a quarter over)")]
    public void Of_ATimeOverTheToleranceOfItsBaseline_Passes_AndSaysSoAgainstTheBaseline(
        long median, long percentile99, string said)
    {
        var measurement = Measured with { MedianNanoseconds = median, Percentile99Nanoseconds = percentile99 };

        var judgement = ScenarioJudgement.Of(Scenario, measurement, Baseline);

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.Passes, Is.True);
        Assert.That(judgement.AgainstTheBaseline, Has.One.EqualTo(said));
    }

    [TestCase(110_000, 139_500, "median", TestName = "{m}(the median, exactly a tenth over)")]
    [TestCase(54_600, 250_000, "99th percentile", TestName = "{m}(the 99th percentile, exactly a quarter over)")]
    public void Of_ATimeExactlyAtTheRegressionBudgetOfItsBaseline_Passes(
        long median, long percentile99, string time)
    {
        var measurement = Measured with { MedianNanoseconds = median, Percentile99Nanoseconds = percentile99 };

        var judgement = ScenarioJudgement.Of(Scenario, measurement, Baseline);

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.AgainstTheBaseline, Has.None.Contains("tolerance"));
        Assert.That(judgement.AgainstTheBaseline, Has.One.Contains($"the {time} of"));
    }

    // Shown whichever way the difference went and however small it is: the baseline is what the report has to
    // say about this machine's history, and a run that got faster is as much information as one that got
    // slower.
    [Test]
    public void Of_TimesUnderTheirBaseline_SaysTheStoredBaselineAndTheDifference()
    {
        var measurement = Measured with { MedianNanoseconds = 54_600, Percentile99Nanoseconds = 140_000 };

        var judgement = ScenarioJudgement.Of(Scenario, measurement, Baseline);

        Assert.That(
            judgement.AgainstTheBaseline,
            Is.EqualTo(new[]
            {
                "economicon:diag-load: the median of 54600 ns is -45.4 % against its baseline of 100000 ns.",
                "economicon:diag-load: the 99th percentile of 140000 ns is -30.0 % against its baseline of "
                    + "200000 ns.",
            }));
    }

    // A baseline file may hold a time of 0 ns (BaselineEntry reads every time from 0 upwards), and nothing is
    // a percentage of zero. The tolerance is still decided, on whole nanoseconds: every time above 0 ns is
    // beyond any percentage of it, and 0 ns itself is not.
    [TestCase(
        54_600,
        "economicon:diag-load: the median of 54600 ns has a baseline of 0 ns, which nothing can be a "
            + "percentage of; it is beyond the 10 % tolerance.",
        TestName = "{m}(a measured time above it)")]
    [TestCase(
        0,
        "economicon:diag-load: the median of 0 ns has a baseline of 0 ns, which nothing can be a percentage "
            + "of.",
        TestName = "{m}(a measured time of 0 ns too)")]
    public void Of_ABaselineOfZeroNanoseconds_SaysNoPercentageCanDescribeIt(long median, string said)
    {
        var measurement = Measured with { MedianNanoseconds = median };

        var judgement = ScenarioJudgement.Of(Scenario, measurement, new ScenarioBaseline(0, 0, 0));

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.AgainstTheBaseline, Has.One.EqualTo(said));
    }

    // The maximum swung between 487 and 992 µs on unchanged code in M0, so it is held to the scenario's own
    // budget and not to the baseline (goal.md, *Performance*).
    [Test]
    public void Of_AMaximumFarOverItsBaselineButWithinTheScenariosBudget_Passes()
    {
        var measurement = Measured with { MaximumNanoseconds = 1_999_999 };

        var judgement = ScenarioJudgement.Of(Scenario, measurement, new ScenarioBaseline(54_600, 139_500, 100_000));

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.AgainstTheBaseline, Has.None.Contains("maximum"));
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
        Assert.That(judgement.AgainstTheBaseline, Is.Empty);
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

    // The one scenario the zero-byte rule is relaxed for states the bytes a tick of it may allocate, which
    // every other scenario leaves at none (work/m2-field-images/questions.md, Q1: .NET 10 has no deflater
    // that can be reused for a second image, so making a picture cannot reach zero).
    private static readonly BenchmarkScenario WithAnAllowance = new(
        "economicon:field-image",
        warmUpTicks: 5,
        measuredTicks: 101,
        new TickBudget(
            Median: TimeSpan.FromMilliseconds(500),
            Percentile99: TimeSpan.FromMilliseconds(500),
            Maximum: TimeSpan.FromMilliseconds(500)),
        static _ => static _ => { })
    {
        BytesAllowedPerTick = 512,
    };

    [TestCase(280 * 101, TestName = "{m}(what an image really costs)")]
    [TestCase(512 * 101, TestName = "{m}(exactly the whole allowance)")]
    public void Of_TicksThatAllocatedWithinTheScenariosAllowance_Passes(long allocated)
    {
        var measurement = Measured with { AllocatedBytes = allocated };

        var judgement = ScenarioJudgement.Of(
            WithAnAllowance, measurement, new ScenarioBaseline(54_600, 139_500, 532_000));

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.Passes, Is.True);
    }

    // A regression that allocated per pixel, per row or on the large object heap is far past the allowance,
    // which is what keeps the relaxed rule worth running.
    [Test]
    public void Of_TicksThatAllocatedPastTheScenariosAllowance_FailsNamingTheAllowanceAndTheBytes()
    {
        var measurement = Measured with { AllocatedBytes = (512 * 101) + 1 };

        var judgement = ScenarioJudgement.Of(
            WithAnAllowance, measurement, new ScenarioBaseline(54_600, 139_500, 532_000));

        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(
            judgement.Failures[0],
            Does.Contain(WithAnAllowance.Name).And.Contains("51713").And.Contains("512").And.Contains("51712"));
    }
}
