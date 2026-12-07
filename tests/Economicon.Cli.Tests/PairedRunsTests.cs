// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The two builds run alternately in pairs: one pass of each build a pair, which of them goes first drawn
/// from the seed the run prints, and each pair's two medians kept together for the comparison.
/// </summary>
public class PairedRunsTests
{
    private const string TheScenario = "engine:diag-load";
    private const string AnotherScenario = "engine:clearing";

    [Test]
    public void Of_EachPair_RunsEachBuildOnceInTheOrderItReports()
    {
        var ran = new List<ComparedBuild>();
        var theBase = new FakeBuild(ComparedBuild.Base, ran, static pass => Measured(57_000 + pass));
        var theHead = new FakeBuild(ComparedBuild.Head, ran, static pass => Measured(58_000 + pass));

        var runs = PairedRuns.Of(theBase.Pass, theHead.Pass, pairs: 12, seed: 7);

        Assert.That(runs.Pairs, Is.EqualTo(12));
        Assert.That(runs.Seed, Is.EqualTo(7));
        Assert.That(ran, Is.EqualTo(runs.RanFirst.SelectMany(first => new[] { first, Behind(first) })));
    }

    [Test]
    public void Of_TwelvePairs_DrawsAnOrderThatIsNotTheSameInEveryPair()
    {
        var runs = PairedRuns.Of(APassOf(57_000), APassOf(58_000), pairs: 12, seed: 7);

        Assert.That(runs.RanFirst, Does.Contain(ComparedBuild.Base));
        Assert.That(runs.RanFirst, Does.Contain(ComparedBuild.Head));
    }

    [Test]
    public void Of_TheSameSeedTwice_DrawsTheSameOrders()
    {
        var once = PairedRuns.Of(APassOf(57_000), APassOf(58_000), pairs: 12, seed: 7);
        var again = PairedRuns.Of(APassOf(57_000), APassOf(58_000), pairs: 12, seed: 7);

        Assert.That(again.RanFirst, Is.EqualTo(once.RanFirst));
    }

    [Test]
    public void Of_ADifferentSeed_DrawsOtherOrders()
    {
        var one = PairedRuns.Of(APassOf(57_000), APassOf(58_000), pairs: 12, seed: 7);
        var other = PairedRuns.Of(APassOf(57_000), APassOf(58_000), pairs: 12, seed: 8);

        Assert.That(other.RanFirst, Is.Not.EqualTo(one.RanFirst));
    }

    [Test]
    public void Of_SixPairs_KeepsTheTwoBuildsMediansOfEachPairTogether()
    {
        var theBase = new FakeBuild(ComparedBuild.Base, [], static pass => Measured(57_000 + pass));
        var theHead = new FakeBuild(ComparedBuild.Head, [], static pass => Measured(58_000 + pass));

        var runs = PairedRuns.Of(theBase.Pass, theHead.Pass, pairs: 6, seed: 3);

        Assert.That(runs.Scenarios.Single().Scenario, Is.EqualTo(TheScenario));
        Assert.That(
            runs.Scenarios.Single().Pairs,
            Is.EqualTo(new MeasuredPair[]
            {
                new(57_000, 58_000), new(57_001, 58_001), new(57_002, 58_002),
                new(57_003, 58_003), new(57_004, 58_004), new(57_005, 58_005),
            }));
    }

    [Test]
    public void Of_PassesOfTwoScenarios_PairsEachOfThemUnderItsOwnName()
    {
        var theBase = new FakeBuild(ComparedBuild.Base, [], static pass => Measured(57_000 + pass, 12_000 + pass));
        var theHead = new FakeBuild(ComparedBuild.Head, [], static pass => Measured(58_000 + pass, 13_000 + pass));

        var runs = PairedRuns.Of(theBase.Pass, theHead.Pass, pairs: 6, seed: 3);

        Assert.That(runs.Scenarios.Select(static of => of.Scenario), Is.EqualTo(new[] { AnotherScenario, TheScenario }));
        Assert.That(runs.Scenarios[0].Pairs[5], Is.EqualTo(new MeasuredPair(12_005, 13_005)));
        Assert.That(runs.Scenarios[1].Pairs[5], Is.EqualTo(new MeasuredPair(57_005, 58_005)));
    }

    [Test]
    public void Of_APassThatThrows_StopsNamingTheBuildThePairAndWhatItThrew()
    {
        var theHead = new FakeBuild(
            ComparedBuild.Head,
            [],
            static pass => pass == 2
                ? throw new IOException("econ.dll was not where the base build was built")
                : Measured(58_000));

        var threw = Assert.Throws<InvalidOperationException>(
            () => PairedRuns.Of(APassOf(57_000), theHead.Pass, pairs: 6, seed: 3));

        Assert.That(
            threw.Message,
            Is.EqualTo(
                "The head build's pass in pair 3 of 6 threw IOException: 'econ.dll was not where the base "
                + "build was built'. The comparison stopped there."));
        Assert.That(threw.InnerException, Is.TypeOf<IOException>());
    }

    [Test]
    public void Of_APassThatMeasuredNothingForAScenarioAnotherPassDid_StopsNamingTheBuildThePairAndTheScenario()
    {
        var theBase = new FakeBuild(
            ComparedBuild.Base, [], static pass => pass == 2 ? Measured() : Measured(57_000));

        var threw = Assert.Throws<InvalidOperationException>(
            () => PairedRuns.Of(theBase.Pass, APassOf(58_000), pairs: 6, seed: 3));

        Assert.That(
            threw.Message,
            Is.EqualTo(
                "The base build's pass in pair 3 of 6 measured nothing for 'engine:diag-load', which 5 of "
                + "its own passes measured. The comparison stopped there."));
    }

    // A scenario one build does not have at all - added, renamed or removed between the two commits - is not
    // a broken pass. It is kept apart from the pairs with the build that measured it, so the scenarios both
    // builds do have are still compared and this one still reaches the report (goal.md, outcome 1).
    [Test]
    public void Of_AScenarioOnlyTheHeadBuildMeasured_KeepsItApartFromThePairsWithItsRuns()
    {
        var runs = PairedRuns.Of(APassOf(57_000), APassOf(58_000, 13_000), pairs: 6, seed: 3);

        Assert.That(runs.Scenarios.Single().Scenario, Is.EqualTo(TheScenario));
        var only = runs.OnlyOneBuildMeasured.Single();
        Assert.That(only.Scenario, Is.EqualTo(AnotherScenario));
        Assert.That(only.MeasuredBy, Is.EqualTo(ComparedBuild.Head));
        Assert.That(only.Runs, Is.EqualTo(Enumerable.Repeat(MeasurementOf(13_000), 6)));
    }

    [Test]
    public void Of_AScenarioOnlyTheBaseBuildMeasured_KeepsItApartFromThePairsWithItsRuns()
    {
        var runs = PairedRuns.Of(APassOf(57_000, 12_000), APassOf(58_000), pairs: 6, seed: 3);

        Assert.That(runs.Scenarios.Single().Scenario, Is.EqualTo(TheScenario));
        var only = runs.OnlyOneBuildMeasured.Single();
        Assert.That(only.Scenario, Is.EqualTo(AnotherScenario));
        Assert.That(only.MeasuredBy, Is.EqualTo(ComparedBuild.Base));
        Assert.That(only.Runs, Is.EqualTo(Enumerable.Repeat(MeasurementOf(12_000), 6)));
    }

    // Two builds whose suites have nothing in common: a comparison that compared nothing may not answer
    // "no slowdown", so it stops and says what each build measured alone.
    [Test]
    public void Of_TwoBuildsWithNoScenarioInCommon_StopsSayingWhatEachOfThemMeasuredAlone()
    {
        var threw = Assert.Throws<InvalidOperationException>(
            () => PairedRuns.Of(
                APassOfOnly(TheScenario, 57_000), APassOfOnly(AnotherScenario, 13_000), pairs: 6, seed: 3));

        Assert.That(
            threw.Message,
            Is.EqualTo(
                "No scenario was measured by both builds over 6 pairs, so there is nothing to compare: "
                + "'engine:clearing' (head), 'engine:diag-load' (base)."));
    }

    [Test]
    public void Of_PassesThatMeasuredNoScenarioAtAll_StopsSayingThereIsNothingToCompare()
    {
        var threw = Assert.Throws<InvalidOperationException>(
            () => PairedRuns.Of(APassOf(), APassOf(), pairs: 6, seed: 3));

        Assert.That(
            threw.Message,
            Is.EqualTo("Neither build measured a single scenario over 6 pairs. There is nothing to compare."));
    }

    [Test]
    public void Of_FewerPairsThanAComparisonNeeds_ThrowsNamingTheFewest()
    {
        var threw = Assert.Throws<ArgumentException>(
            () => PairedRuns.Of(APassOf(57_000), APassOf(58_000), pairs: 5, seed: 3));

        Assert.That(
            threw.Message,
            Does.StartWith("A comparison runs between 6 and 64 pairs, and was asked for 5."));
    }

    [Test]
    public void Of_MorePairsThanAComparisonTakes_ThrowsNamingTheMost()
    {
        var threw = Assert.Throws<ArgumentException>(
            () => PairedRuns.Of(APassOf(57_000), APassOf(58_000), pairs: 65, seed: 3));

        Assert.That(
            threw.Message,
            Does.StartWith("A comparison runs between 6 and 64 pairs, and was asked for 65."));
    }

    [Test]
    public void DefaultPairs_IsAtLeastTheTenPairsTheGoalAsksFor()
    {
        Assert.That(PairedRuns.DefaultPairs, Is.GreaterThanOrEqualTo(10));
        Assert.That(PairedRuns.DefaultPairs, Is.InRange(PairedComparison.LeastPairs, PairedComparison.MostPairs));
    }

    // The build that ran second in a pair, which is whichever one did not run first.
    private static ComparedBuild Behind(ComparedBuild first) =>
        first == ComparedBuild.Base ? ComparedBuild.Head : ComparedBuild.Base;

    // What one pass measured: the median of `TheScenario` and, where a second number is given, of
    // `AnotherScenario` too. No number at all is a pass that measured nothing. Only the median matters to
    // pairing, so the rest of a measurement is built from it and nothing here allocated.
    private static Dictionary<string, ScenarioMeasurement> Measured(params long[] medians)
    {
        var pass = new Dictionary<string, ScenarioMeasurement>(StringComparer.Ordinal);
        if (medians.Length > 0)
        {
            pass[TheScenario] = MeasurementOf(medians[0]);
        }

        if (medians.Length > 1)
        {
            pass[AnotherScenario] = MeasurementOf(medians[1]);
        }

        return pass;
    }

    private static ScenarioMeasurement MeasurementOf(long median) =>
        new(median, median * 2, median * 3, Hitches: 0, AllocatedBytes: 0);

    // A build whose every pass measures the same medians, for a test that cares only about the order.
    private static Func<IReadOnlyDictionary<string, ScenarioMeasurement>> APassOf(params long[] medians) =>
        () => Measured(medians);

    // A build whose every pass measures one named scenario and nothing else, for the suites that have
    // nothing in common.
    private static Func<IReadOnlyDictionary<string, ScenarioMeasurement>> APassOfOnly(
        string scenario, long median) =>
        () => new Dictionary<string, ScenarioMeasurement>(StringComparer.Ordinal)
        {
            [scenario] = MeasurementOf(median),
        };

    /// <summary>
    /// A build whose passes answer in turn from <paramref name="pass"/>, counted from zero, and which records
    /// that it ran, so a test can see the order the pairs really ran in.
    /// </summary>
    private sealed class FakeBuild(
        ComparedBuild build,
        List<ComparedBuild> ran,
        Func<int, IReadOnlyDictionary<string, ScenarioMeasurement>> pass)
    {
        private int _passes;

        public IReadOnlyDictionary<string, ScenarioMeasurement> Pass()
        {
            ran.Add(build);
            return pass(_passes++);
        }
    }
}
