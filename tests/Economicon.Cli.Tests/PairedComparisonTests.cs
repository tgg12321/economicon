// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What the paired runs of two builds say about one scenario: the median of the pairs' ratios new/old, the
/// distribution-free interval around it, and whether that interval puts the new code more than the tolerance
/// over the build it was measured against.
/// </summary>
public class PairedComparisonTests
{
    // The 12 pairs T1 measured on the owner's PC, base and head compiled from the same source, so their
    // ratio is the method's own noise floor and nothing else (work/bench-ab/t1-spike/pairs-unchanged.json,
    // each pair's two `medianNs`).
    private static readonly MeasuredPair[] UnchangedCode =
    [
        new(57_900, 57_700), new(57_500, 57_400), new(57_600, 57_500), new(58_400, 57_200),
        new(57_500, 58_000), new(57_500, 57_300), new(57_400, 57_200), new(57_300, 57_800),
        new(57_300, 57_400), new(57_500, 57_700), new(57_100, 58_400), new(57_500, 58_000),
    ];

    // The 12 pairs T1 measured against the build carrying a deliberate spin of 20 % of `diag-load`'s median
    // (work/bench-ab/t1-spike/pairs-slowed.json). Measured effect on a quiet PC: +19.4 %.
    private static readonly MeasuredPair[] SlowedBuild =
    [
        new(57_700, 68_900), new(57_400, 68_700), new(57_400, 68_700), new(57_400, 68_600),
        new(57_300, 68_600), new(57_600, 68_500), new(57_200, 69_100), new(60_000, 71_000),
        new(59_800, 71_300), new(59_700, 69_600), new(57_400, 68_300), new(57_600, 68_200),
    ];

    [Test]
    public void Of_ThePairsMeasuredOfUnchangedCode_PassesWithAnIntervalThatContainsOne()
    {
        var comparison = PairedComparison.Of(UnchangedCode);

        Assert.That(comparison.MedianRatio.Ratio, Is.EqualTo(57_500d / 57_600).Within(1e-12));
        Assert.That(comparison.LowerBound.Ratio, Is.LessThanOrEqualTo(1.0));
        Assert.That(comparison.UpperBound.Ratio, Is.GreaterThanOrEqualTo(1.0));
        Assert.That(comparison.LowerBound, Is.EqualTo(new MeasuredPair(57_500, 57_300)));
        Assert.That(comparison.UpperBound, Is.EqualTo(new MeasuredPair(57_500, 58_000)));
        Assert.That(comparison.Passes, Is.True);
    }

    [Test]
    public void Of_ThePairsMeasuredOfADeliberatelySlowedBuild_FailsWithTheWholeIntervalOverTheTolerance()
    {
        var comparison = PairedComparison.Of(SlowedBuild);

        Assert.That(comparison.MedianRatio.Ratio, Is.EqualTo(71_300d / 59_800).Within(1e-12));
        Assert.That(comparison.LowerBound.Ratio, Is.EqualTo(68_200d / 57_600).Within(1e-12));
        Assert.That(comparison.UpperBound.Ratio, Is.EqualTo(68_700d / 57_400).Within(1e-12));
        Assert.That(comparison.LowerBound.IsSlowerByMoreThan(PairedComparison.TolerancePercent), Is.True);
        Assert.That(comparison.Passes, Is.False);
    }

    [Test]
    public void Of_PairsWhoseTwoBuildsMeasuredTheSame_PassesWithAnIntervalOfExactlyOne()
    {
        // Every pair's ratio is exactly one, and the pairs differ from each other, so the interval is drawn
        // from varying data and still closes on one.
        MeasuredPair[] pairs =
        [
            new(57_300, 57_300), new(57_400, 57_400), new(57_500, 57_500), new(57_600, 57_600),
            new(57_700, 57_700), new(57_800, 57_800), new(57_900, 57_900), new(58_000, 58_000),
            new(58_100, 58_100), new(58_200, 58_200), new(58_300, 58_300), new(58_400, 58_400),
        ];

        var comparison = PairedComparison.Of(pairs);

        Assert.That(comparison.MedianRatio.Ratio, Is.EqualTo(1.0));
        Assert.That(comparison.LowerBound.Ratio, Is.EqualTo(1.0));
        Assert.That(comparison.UpperBound.Ratio, Is.EqualTo(1.0));
        Assert.That(comparison.Passes, Is.True);
    }

    [Test]
    public void Of_EveryPairAFifthSlower_FailsWithTheWholeIntervalOverTheTolerance()
    {
        MeasuredPair[] pairs =
        [
            new(57_300, 68_760), new(57_400, 68_880), new(57_500, 69_000), new(57_600, 69_120),
            new(57_700, 69_240), new(57_800, 69_360), new(57_900, 69_480), new(58_000, 69_600),
            new(58_100, 69_720), new(58_200, 69_840), new(58_300, 69_960), new(58_400, 70_080),
        ];

        var comparison = PairedComparison.Of(pairs);

        Assert.That(comparison.MedianRatio.Ratio, Is.EqualTo(1.2).Within(1e-12));
        Assert.That(comparison.LowerBound.Ratio, Is.EqualTo(1.2).Within(1e-12));
        Assert.That(comparison.UpperBound.Ratio, Is.EqualTo(1.2).Within(1e-12));
        Assert.That(comparison.LowerBound.IsSlowerByMoreThan(PairedComparison.TolerancePercent), Is.True);
        Assert.That(comparison.Passes, Is.False);
    }

    [Test]
    public void Of_TwelvePairsInNoParticularOrder_SortsThemAndTakesTheBoundsFromTheThirdAndTheTenth()
    {
        // One base time throughout, so the pair with the nth smallest head time has the nth smallest ratio.
        // Handed over shuffled: the comparison has to sort them. The median is the 6th by nearest rank, the
        // rule every percentile in a report is taken by, and 12 pairs reach 96.1 % at the 3rd and the 10th.
        MeasuredPair[] pairs =
        [
            new(100_000, 100_600), new(100_000, 100_200), new(100_000, 101_200), new(100_000, 100_900),
            new(100_000, 100_100), new(100_000, 100_700), new(100_000, 101_000), new(100_000, 100_300),
            new(100_000, 100_800), new(100_000, 100_400), new(100_000, 101_100), new(100_000, 100_500),
        ];

        var comparison = PairedComparison.Of(pairs);

        Assert.That(comparison.MedianRatio.HeadNanoseconds, Is.EqualTo(100_600));
        Assert.That(comparison.LowerBound.HeadNanoseconds, Is.EqualTo(100_300));
        Assert.That(comparison.UpperBound.HeadNanoseconds, Is.EqualTo(101_000));
        Assert.That(comparison.CoveragePerMille, Is.EqualTo(961));
        Assert.That(comparison.Pairs, Is.EqualTo(12));
    }

    [Test]
    public void Of_TwentyPairs_TakesTheBoundsFromTheSixthAndTheFifteenthAtTheCoverageTheLiteratureGives()
    {
        // Burke's worked example of the same interval (STAT COE-Report-08-2016, appendix): at n = 20 the
        // 95 % interval for a median runs from the 6th order statistic to the 15th, and its exact coverage
        // is 95.86 %. Our own arithmetic has to land on the same two ranks and the same number.
        var pairs = new MeasuredPair[20];
        for (var pair = 0; pair < pairs.Length; pair++)
        {
            pairs[pair] = new MeasuredPair(100_000, 100_100 + (pair * 100));
        }

        var comparison = PairedComparison.Of(pairs);

        Assert.That(comparison.LowerBound.HeadNanoseconds, Is.EqualTo(100_600));
        Assert.That(comparison.UpperBound.HeadNanoseconds, Is.EqualTo(101_500));
        Assert.That(comparison.CoveragePerMille, Is.EqualTo(958));
    }

    [Test]
    public void Of_TheFewestPairsAnIntervalNeeds_TakesTheBoundsFromTheSmallestAndTheLargest()
    {
        // At six pairs only the whole range reaches 95 %, and it reaches 96.9 %.
        var pairs = new MeasuredPair[PairedComparison.LeastPairs];
        for (var pair = 0; pair < pairs.Length; pair++)
        {
            pairs[pair] = new MeasuredPair(100_000, 100_100 + (pair * 100));
        }

        var comparison = PairedComparison.Of(pairs);

        Assert.That(comparison.LowerBound.HeadNanoseconds, Is.EqualTo(100_100));
        Assert.That(comparison.UpperBound.HeadNanoseconds, Is.EqualTo(100_600));
        Assert.That(comparison.CoveragePerMille, Is.EqualTo(968));
    }

    [Test]
    public void Of_TheMostPairsTheComparisonTakes_TakesTheBoundsFromTheTwentyFourthAndTheFortyFirst()
    {
        // The largest binomial arithmetic the type permits: C(64, 32) is about 1.8e18, and the sums and
        // products it goes into have to stay exact. 64 pairs reach 96.7 % at the 24th and the 41st.
        var pairs = new MeasuredPair[PairedComparison.MostPairs];
        for (var pair = 0; pair < pairs.Length; pair++)
        {
            pairs[pair] = new MeasuredPair(100_000, 100_100 + (pair * 100));
        }

        var comparison = PairedComparison.Of(pairs);

        Assert.That(comparison.LowerBound.HeadNanoseconds, Is.EqualTo(102_400));
        Assert.That(comparison.UpperBound.HeadNanoseconds, Is.EqualTo(104_100));
        Assert.That(comparison.CoveragePerMille, Is.EqualTo(967));
    }

    [Test]
    public void Of_FewerPairsThanAnIntervalNeeds_ThrowsNamingTheFewest()
    {
        // At five pairs no pair of order statistics reaches 95 %, so a comparison that answered anyway would
        // never fail however slow the new code was.
        var pairs = UnchangedCode[..(PairedComparison.LeastPairs - 1)];

        var thrown = Assert.Throws<ArgumentException>(() => PairedComparison.Of(pairs));

        Assert.That(thrown!.Message, Does.Contain($"at least {PairedComparison.LeastPairs}"));
        Assert.That(thrown.Message, Does.Contain($"given {PairedComparison.LeastPairs - 1}"));
    }

    [Test]
    public void Of_MorePairsThanTheComparisonTakes_ThrowsNamingTheMost()
    {
        var pairs = new MeasuredPair[PairedComparison.MostPairs + 1];
        Array.Fill(pairs, new MeasuredPair(57_500, 57_500));

        var thrown = Assert.Throws<ArgumentException>(() => PairedComparison.Of(pairs));

        Assert.That(thrown!.Message, Does.Contain($"at most {PairedComparison.MostPairs}"));
        Assert.That(thrown.Message, Does.Contain($"given {PairedComparison.MostPairs + 1}"));
    }

    [TestCase(0L, 57_500L, TestName = "{m}(nothing measured for the base build)")]
    [TestCase(57_500L, 0L, TestName = "{m}(nothing measured for the new build)")]
    [TestCase(-1L, 57_500L, TestName = "{m}(a negative time)")]
    public void Of_APairWhoseMedianIsNotAPositiveTime_ThrowsNamingThePairAndItsTimes(
        long baseNanoseconds, long headNanoseconds)
    {
        var pairs = UnchangedCode.ToArray();
        pairs[3] = new MeasuredPair(baseNanoseconds, headNanoseconds);

        var thrown = Assert.Throws<ArgumentException>(() => PairedComparison.Of(pairs));

        Assert.That(thrown!.Message, Does.Contain("Pair 4"));
        Assert.That(thrown.Message, Does.Contain($"{baseNanoseconds} ns against {headNanoseconds} ns"));
    }

    [Test]
    public void Of_AMedianRatioOverTheToleranceWhoseIntervalStraddlesIt_Passes()
    {
        // One base time throughout, so the pair with the nth smallest head time has the nth smallest ratio,
        // and 12 pairs put the bounds at the 3rd and the 10th and the median by nearest rank at the 6th. The
        // three ratios are chosen to fall on either side of the 5 % tolerance: the lower bound 2 % over the
        // base build, the median 8 % and the upper bound 12 %. Load that hit the new build harder in most
        // pairs looks exactly like this, and a judgement that read the median or the upper bound would call
        // it a slowdown; only the whole interval being above the tolerance may fail a run.
        MeasuredPair[] pairs =
        [
            new(100_000, 100_000), new(100_000, 101_000), new(100_000, 102_000), new(100_000, 106_000),
            new(100_000, 107_000), new(100_000, 108_000), new(100_000, 109_000), new(100_000, 110_000),
            new(100_000, 111_000), new(100_000, 112_000), new(100_000, 113_000), new(100_000, 114_000),
        ];

        var comparison = PairedComparison.Of(pairs);

        Assert.That(comparison.LowerBound, Is.EqualTo(new MeasuredPair(100_000, 102_000)));
        Assert.That(comparison.MedianRatio, Is.EqualTo(new MeasuredPair(100_000, 108_000)));
        Assert.That(comparison.UpperBound, Is.EqualTo(new MeasuredPair(100_000, 112_000)));
        Assert.That(
            comparison.LowerBound.IsSlowerByMoreThan(PairedComparison.TolerancePercent),
            Is.False,
            "the lower bound is inside the tolerance, which is what the verdict turns on");
        Assert.That(comparison.MedianRatio.IsSlowerByMoreThan(PairedComparison.TolerancePercent), Is.True);
        Assert.That(comparison.UpperBound.IsSlowerByMoreThan(PairedComparison.TolerancePercent), Is.True);
        Assert.That(comparison.Passes, Is.True);
    }

    [Test]
    public void Of_ALowerBoundOverTheToleranceWithFasterPairsUnderIt_Fails()
    {
        // The same 12 pairs on one base time, moved up by one so the 3rd smallest ratio - the lower bound -
        // is 6 % over the base build while the two pairs below it, at 0 % and 2 %, are inside the tolerance.
        // Which rank the bound is taken from is pinned by the tests above; what this case adds is the
        // verdict's consequence of that rank: a run fails on a slowdown this consistent even though pairs of
        // it came in inside the tolerance.
        MeasuredPair[] pairs =
        [
            new(100_000, 100_000), new(100_000, 102_000), new(100_000, 106_000), new(100_000, 107_000),
            new(100_000, 108_000), new(100_000, 109_000), new(100_000, 110_000), new(100_000, 111_000),
            new(100_000, 112_000), new(100_000, 113_000), new(100_000, 114_000), new(100_000, 115_000),
        ];

        var comparison = PairedComparison.Of(pairs);

        Assert.That(comparison.LowerBound, Is.EqualTo(new MeasuredPair(100_000, 106_000)));
        Assert.That(
            comparison.LowerBound.IsSlowerByMoreThan(PairedComparison.TolerancePercent),
            Is.True,
            "the lower bound is over the tolerance even though the two fastest pairs are not");
        Assert.That(comparison.Passes, Is.False);
    }

    [TestCase(21_000L, true, TestName = "{m}(exactly at the tolerance)")]
    [TestCase(21_001L, false, TestName = "{m}(one nanosecond over it)")]
    public void Of_ALowerBoundAtTheTolerance_PassesAndOneNanosecondOverItFails(long headNanoseconds, bool passes)
    {
        // 21,000 ns over 20,000 ns is exactly 105 %: the tolerance, and still a pass. Every pair the same, so
        // the lower bound is that pair and the judgement turns on this one nanosecond alone.
        var pairs = new MeasuredPair[12];
        Array.Fill(pairs, new MeasuredPair(20_000, headNanoseconds));

        var comparison = PairedComparison.Of(pairs);

        Assert.That(comparison.Passes, Is.EqualTo(passes));
    }

    [Test]
    public void Test_TheNameAReportPrintsBesideTheNumbers_SaysTheStatisticAndTheKindOfInterval()
    {
        Assert.That(
            PairedComparison.Test,
            Is.EqualTo("median pair ratio, distribution-free interval from order statistics"));
    }
}
