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

    // The same scenario under the presentation acceptance's policy: a difference from its stored baseline
    // fails it rather than only being reported (BenchmarkScenario.JudgedAgainstItsBaseline).
    private static readonly BenchmarkScenario JudgedByItsBaseline = new(
        Scenario.Name, Scenario.WarmUpTicks, Scenario.MeasuredTicks, Scenario.Budget, static _ => static _ => { })
    {
        JudgedAgainstItsBaseline = true,
    };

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

    // A drawn scenario that loads while it draws reports the loading threads' bytes and still allows its
    // frame thread none (work/m4-frame-bench/goal.md, "Loading and refill remain inside the measured proof"):
    // a scenario-wide MayAllocate cannot exempt the thread the frames run on.
    [Test]
    public void Of_ATickThreadThatAllocatedUnderMayAllocate_FailsNamingTheTickThreadsOwnBytes()
    {
        var loads = new BenchmarkScenario(
            "economicon:frame-load",
            warmUpTicks: 1,
            measuredTicks: 5,
            Scenario.Budget,
            static _ => static _ => { })
        {
            MayAllocate = true,
            TickThreadMustAllocateNothing = true,
        };
        var measurement = Measured with { AllocatedBytes = 4_000_024, AllocatedOnTheTickThread = 24 };

        var judgement = ScenarioJudgement.Of(loads, measurement, Baseline);

        Assert.That(judgement.Passes, Is.False);
        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(
            judgement.Failures[0],
            Does.Contain("24").And.Contains("bytes").And.Not.Contains("4000024"));
    }

    [Test]
    public void Of_LoadingThreadsThatAllocatedAndATickThreadThatDidNot_Passes()
    {
        var loads = new BenchmarkScenario(
            "economicon:frame-load",
            warmUpTicks: 1,
            measuredTicks: 5,
            Scenario.Budget,
            static _ => static _ => { })
        {
            MayAllocate = true,
            TickThreadMustAllocateNothing = true,
        };
        var measurement = Measured with { AllocatedBytes = 4_000_000, AllocatedOnTheTickThread = 0 };

        var judgement = ScenarioJudgement.Of(loads, measurement, Baseline);

        Assert.That(judgement.Passes, Is.True);
        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.Measurement.AllocatedOnTheTickThread, Is.Zero);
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

    // The presentation acceptance policy: for a scenario that declares its baseline judges it, a median a
    // tenth over or a 99th percentile a quarter over is a regression and fails the row, while the same
    // difference on every other scenario stays information (goal.md, *Owner-PC baselines*). The equality
    // cases below pass, so the rule is "over", not "at".
    [TestCase(110_000, 139_500, TestName = "{m}(the median, exactly a tenth over)")]
    [TestCase(54_600, 250_000, TestName = "{m}(the 99th percentile, exactly a quarter over)")]
    public void Of_AJudgedScenarioExactlyAtTheRegressionLimit_Passes(long median, long percentile99)
    {
        var measurement = Measured with { MedianNanoseconds = median, Percentile99Nanoseconds = percentile99 };

        var judgement = ScenarioJudgement.Of(JudgedByItsBaseline, measurement, Baseline);

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.Passes, Is.True);
        Assert.That(judgement.AgainstTheBaseline, Has.None.Contains("tolerance"));
    }

    [TestCase(
        110_001,
        139_500,
        "median",
        TestName = "{m}(the median, a nanosecond past a tenth over)")]
    [TestCase(
        54_600,
        250_001,
        "99th percentile",
        TestName = "{m}(the 99th percentile, a nanosecond past a quarter over)")]
    public void Of_AJudgedScenarioAPointOverTheRegressionLimit_FailsNamingTheTimeAndItsBaseline(
        long median, long percentile99, string time)
    {
        var measurement = Measured with { MedianNanoseconds = median, Percentile99Nanoseconds = percentile99 };

        var judgement = ScenarioJudgement.Of(JudgedByItsBaseline, measurement, Baseline);

        Assert.That(judgement.Passes, Is.False);
        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(
            judgement.Failures[0],
            Does.Contain(JudgedByItsBaseline.Name).And.Contains($"the {time} of").And.Contains("tolerance"));

        // The same line is still reported as information, so the report reads the same whichever rule a
        // reader came for.
        Assert.That(judgement.AgainstTheBaseline, Has.One.EqualTo(judgement.Failures[0]));
    }

    // The maximum is held to the scenario's own budget alone for a judged row too: it swung between 487 and
    // 992 µs on unchanged code in M0, so a regression rule over it would fail on the load of the moment.
    [Test]
    public void Of_AJudgedScenarioWhoseMaximumIsFarOverItsBaseline_Passes()
    {
        var measurement = Measured with { MaximumNanoseconds = 1_999_999 };

        var judgement = ScenarioJudgement.Of(
            JudgedByItsBaseline, measurement, new ScenarioBaseline(54_600, 139_500, 100_000));

        Assert.That(judgement.Failures, Is.Empty);
    }

    // The absolute budget and the zero-byte rule fail a judged row on their own, whatever its baseline says:
    // a run within a tenth of a slow baseline is still over the epic's frame (goal.md, "absolute scene
    // budgets and zero allocation still fail independently").
    [Test]
    public void Of_AJudgedScenarioWithinItsBaselineButOverItsBudgetAndAllocating_FailsOnBoth()
    {
        var measurement = Measured with { MedianNanoseconds = 250_000, AllocatedBytes = 24 };

        var judgement = ScenarioJudgement.Of(
            JudgedByItsBaseline, measurement, new ScenarioBaseline(250_000, 200_000, 532_000));

        Assert.That(judgement.Passes, Is.False);
        Assert.That(judgement.Failures, Has.One.Contains("over its budget"));
        Assert.That(judgement.Failures, Has.One.Contains("bytes"));
        Assert.That(judgement.Failures, Has.None.Contains("tolerance"));
    }

    // A judged row with no baseline at all fails as every scenario does, and in the same words: the policy
    // judges a difference, and there is no difference to judge.
    [Test]
    public void Of_AJudgedScenarioWithNoBaseline_FailsAsBaselineMissing()
    {
        var judgement = ScenarioJudgement.Of(JudgedByItsBaseline, Measured, baseline: null);

        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(judgement.Failures[0], Does.Contain("missing"));
        Assert.That(judgement.OnlyTheBaselineIsMissing, Is.True);
    }

    // A baseline this machine holds under another shape is not this run's history: the row fails naming both
    // shapes, so whoever reads it records a first baseline for this one rather than reading a number that
    // measured other work (goal.md, "a workload or metric that is not comparable must be named distinctly").
    [Test]
    public void Of_AScenarioWhoseBaselineIsStoredUnderAnotherShape_FailsNamingBothShapes()
    {
        var shape = new BaselineShape(
            "direct3d12, 2560x1440, 1 frame in flight",
            ["direct3d12, 2560x1440, 2 frames in flight", BaselineFile.NoShape]);

        var judgement = ScenarioJudgement.Of(Scenario, Measured, baseline: null, shape: shape);

        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(
            judgement.Failures[0],
            Does.Contain("2 frames in flight")
                .And.Contains(BaselineFile.NoShape)
                .And.Contains("1 frame in flight")
                .And.Contains("not comparable")
                .And.Contains("never written over"));

        // Still the one failure a run may be recorded towards: the identity is new and recording it writes
        // over none of the shapes the file holds.
        Assert.That(judgement.OnlyTheBaselineIsMissing, Is.True);
    }

    // A shape this machine already holds is read against that shape's own baseline, so a scenario that
    // declares one is judged exactly as one that declares none once its first baseline exists.
    [Test]
    public void Of_AScenarioWhoseOwnShapeIsStored_IsJudgedAgainstItWithNoComplaintAboutShapes()
    {
        var shape = new BaselineShape("direct3d12, 2560x1440, 2 frames in flight", []);

        var judgement = ScenarioJudgement.Of(Scenario, Measured, Baseline, shape: shape);

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.AgainstTheBaseline, Has.Exactly(2).Items);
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

    // The engine's diagnostics variants: the same eight worlds with the diagnostics switched on, whose
    // median may add a fifth of the median the worlds measured without them (the owner's answer to Q1,
    // work/m1-jobs/questions.md). They have no tick budget of their own, so the allowance is the only
    // limit either of them is held to.
    private const string WithoutTheDiagnostics = "economicon:core-load-8-worlds-no-diagnostics";
    private const int AFifth = 20;

    private static readonly BenchmarkScenario WithTheDiagnostics = new(
        "economicon:core-load-8-worlds-capture-on",
        warmUpTicks: 5,
        measuredTicks: 21,
        new TickBudget(TimeSpan.MaxValue, TimeSpan.MaxValue, TimeSpan.MaxValue),
        static _ => static _ => { })
    {
        AddedCostLimit = new AddedCostLimit(WithoutTheDiagnostics, AFifth),
    };

    // The worlds without the diagnostics at the median this shape measured on the owner's PC
    // (work/m1-jobs/progress.md, T10), rounded to whole milliseconds so a fifth of it is a whole number.
    private static readonly ScenarioMeasurement Unwatched = new(
        MedianNanoseconds: 18_000_000,
        Percentile99Nanoseconds: 20_000_000,
        MaximumNanoseconds: 30_000_000,
        Hitches: 0,
        AllocatedBytes: 0);

    [TestCase(19, TestName = "{m}(a point under the allowance)")]
    [TestCase(20, TestName = "{m}(exactly the allowance)")]
    public void Of_AMedianThatAddsWithinTheScenariosAllowance_Passes(int percentAdded)
    {
        var measurement = Watched(percentAdded);

        var judgement = ScenarioJudgement.Of(
            WithTheDiagnostics, measurement, BaselineOf(measurement), addedCostOver: Unwatched);

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.Passes, Is.True);
    }

    // A fifth is 4.6x what the engine's diagnostics cost this shape today, so only a real change to what
    // they cost a tick brings a run here (questions.md, Q1).
    [Test]
    public void Of_AMedianThatAddsPastTheScenariosAllowance_FailsNamingTheScenarioTheCostAndTheAllowance()
    {
        var measurement = Watched(percentAdded: 21);

        var judgement = ScenarioJudgement.Of(
            WithTheDiagnostics, measurement, BaselineOf(measurement), addedCostOver: Unwatched);

        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(
            judgement.Failures[0],
            Is.EqualTo(
                $"{WithTheDiagnostics.Name}: its median adds 3780000 ns over {WithoutTheDiagnostics}'s median "
                + "of 18000000 ns, more than the 20 % of it that it may add, which is 3600000 ns."));
    }

    // The allowance is a budget, so one with nothing to be read against fails the scenario as a median limit
    // does: an allowance quietly not checked would read as one that held.
    [Test]
    public void Of_AnAllowanceOverAScenarioThatDidNotRunBeforeIt_FailsSayingSo()
    {
        var judgement = ScenarioJudgement.Of(
            WithTheDiagnostics, Unwatched, BaselineOf(Unwatched), addedCostOver: null);

        Assert.Multiple(() =>
        {
            Assert.That(judgement.AddedCost, Is.Null);
            Assert.That(judgement.Failures, Has.Exactly(1).Items);
            Assert.That(
                judgement.Failures[0],
                Is.EqualTo(
                    $"{WithTheDiagnostics.Name}: its median may add 20 % of {WithoutTheDiagnostics}'s, which "
                    + "did not run before it in this pass, so nothing says whether it is within the "
                    + "allowance."));
        });
    }

    // What a reader and an agent come to the pair for: the three differences and the margin left on the
    // median.
    [Test]
    public void Of_AMedianWithinTheAllowance_ReadsTheThreeDifferencesAndTheAllowance()
    {
        var measurement = Watched(percentAdded: 19);

        var judgement = ScenarioJudgement.Of(
            WithTheDiagnostics, measurement, BaselineOf(measurement), addedCostOver: Unwatched);

        Assert.That(
            judgement.AddedCost,
            Is.EqualTo(
                new AddedCost(
                    WithoutTheDiagnostics,
                    MedianNanoseconds: 3_420_000,
                    Percentile99Nanoseconds: 0,
                    MaximumNanoseconds: 0,
                    AllowedMedianNanoseconds: 3_600_000)));
    }

    // A scenario that allows its 99th percentile a share of the other's too, as the engine's
    // core-load-run-report does: the same world over the same ticks with the report recording on, held to
    // econ bench's own regression tolerances of the pass without it (goal.md, *Performance*).
    private static readonly BenchmarkScenario WithTheRecording = new(
        "economicon:core-load-run-report",
        warmUpTicks: 5,
        measuredTicks: 21,
        new TickBudget(TimeSpan.MaxValue, TimeSpan.MaxValue, TimeSpan.MaxValue),
        static _ => static _ => { })
    {
        AddedCostLimit = new AddedCostLimit(WithoutTheDiagnostics, PercentOfItsMedian: 10)
        {
            PercentOfItsPercentile99 = 25,
        },
    };

    [TestCase(24, TestName = "{m}(a point under the allowance)")]
    [TestCase(25, TestName = "{m}(exactly the allowance)")]
    public void Of_A99thPercentileThatAddsWithinTheScenariosAllowance_Passes(int percentAdded)
    {
        var measurement = WhosePercentile99Adds(percentAdded);

        var judgement = ScenarioJudgement.Of(
            WithTheRecording, measurement, BaselineOf(measurement), addedCostOver: Unwatched);

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.Passes, Is.True);
    }

    [Test]
    public void Of_A99thPercentileThatAddsPastTheScenariosAllowance_FailsNamingTheCostAndTheAllowance()
    {
        var measurement = WhosePercentile99Adds(percentAdded: 26);

        var judgement = ScenarioJudgement.Of(
            WithTheRecording, measurement, BaselineOf(measurement), addedCostOver: Unwatched);

        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(
            judgement.Failures[0],
            Is.EqualTo(
                $"{WithTheRecording.Name}: its 99th percentile adds 5200000 ns over {WithoutTheDiagnostics}'s "
                + "99th percentile of 20000000 ns, more than the 25 % of it that it may add, which is "
                + "5000000 ns."));
    }

    // An allowance that names no share of the other's 99th percentile leaves that difference reported and
    // judged by nothing, which is what the diagnostics pair needs: the 99th percentile of their difference
    // swung from -1.2 to +7.4 ms over quiet passes (work/m1-jobs/questions.md, Q1).
    [Test]
    public void Of_A99thPercentileFarOverTheOthersWithNoAllowanceOnIt_Passes()
    {
        var measurement = WhosePercentile99Adds(percentAdded: 40);

        var judgement = ScenarioJudgement.Of(
            WithTheDiagnostics, measurement, BaselineOf(measurement), addedCostOver: Unwatched);

        Assert.That(judgement.Failures, Is.Empty);
        Assert.That(judgement.AddedCost!.Percentile99Nanoseconds, Is.EqualTo(8_000_000));
    }

    // The same times but for a 99th percentile that adds the stated percent of the unwatched one, so the
    // allowance on that number is what decides the pass.
    private static ScenarioMeasurement WhosePercentile99Adds(int percentAdded) =>
        Unwatched with
        {
            Percentile99Nanoseconds =
                Unwatched.Percentile99Nanoseconds + (Unwatched.Percentile99Nanoseconds * percentAdded / 100),
        };

    // The worlds with the diagnostics on: the same times but for a median that adds the stated percent of
    // the unwatched median, so the allowance is what decides the pass.
    private static ScenarioMeasurement Watched(int percentAdded) =>
        Unwatched with
        {
            MedianNanoseconds =
                Unwatched.MedianNanoseconds + (Unwatched.MedianNanoseconds * percentAdded / 100),
        };

    // A baseline of the pass's own times: the difference from a baseline is information and never a failure,
    // so one that matches keeps these tests about the allowance alone.
    private static ScenarioBaseline BaselineOf(ScenarioMeasurement measurement) =>
        new(
            measurement.MedianNanoseconds, measurement.Percentile99Nanoseconds, measurement.MaximumNanoseconds);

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
