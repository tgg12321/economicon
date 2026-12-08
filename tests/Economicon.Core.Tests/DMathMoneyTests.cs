// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Economicon.Core.Tests;

/// <summary>
/// The arithmetic for counts and money, which a simulation holds in <see cref="long"/> units and minor units:
/// a sum, a difference, a product, and an amount scaled by a <see cref="Fixed64"/> rate or price. Each gives
/// the exact result or throws; none of them wraps.
/// </summary>
public class DMathMoneyTests
{
    // 2^32 steps to the whole number, so a raw value of this is a rate of one and half of it is a rate of a
    // half. Restated here rather than read from Fixed64, so the rates below are fixed by the test.
    private const long RawOne = 1L << 32;

    private const long RawHalf = 1L << 31;

    // goal.md's economy scale: a billion billion minor units, the largest money total the engine promises.
    private const long ABillionBillion = 1_000_000_000_000_000_000;

    private const long AHundredThousandTrillion = 100_000_000_000_000_000;

    [TestCase(0L, 0L, 0L)]
    [TestCase(2L, 3L, 5L)]
    [TestCase(-2L, 3L, 1L)]
    [TestCase(-2L, -3L, -5L)]
    [TestCase(AHundredThousandTrillion, AHundredThousandTrillion, 200_000_000_000_000_000L)]
    [TestCase(long.MaxValue - 1, 1L, long.MaxValue)]
    [TestCase(long.MinValue + 1, -1L, long.MinValue)]
    public void Add_TwoLongs_IsTheirExactSum(long left, long right, long expected) =>
        Assert.That(DMath.Add(left, right), Is.EqualTo(expected));

    [TestCase(0L, 0L, 0L)]
    [TestCase(3L, 2L, 1L)]
    [TestCase(2L, 3L, -1L)]
    [TestCase(-2L, -3L, 1L)]
    [TestCase(ABillionBillion, AHundredThousandTrillion, 900_000_000_000_000_000L)]
    [TestCase(long.MaxValue - 1, -1L, long.MaxValue)]
    [TestCase(long.MinValue + 1, 1L, long.MinValue)]
    public void Subtract_TwoLongs_IsTheirExactDifference(long left, long right, long expected) =>
        Assert.That(DMath.Subtract(left, right), Is.EqualTo(expected));

    [TestCase(0L, 0L, 0L)]
    [TestCase(2L, 3L, 6L)]
    [TestCase(-2L, 3L, -6L)]
    [TestCase(-2L, -3L, 6L)]
    [TestCase(long.MaxValue, 1L, long.MaxValue)]
    [TestCase(long.MinValue, 1L, long.MinValue)]
    [TestCase((1L << 62) - 1, 2L, long.MaxValue - 1)]
    [TestCase(1L << 62, -2L, long.MinValue)]
    public void Multiply_TwoLongs_IsTheirExactProduct(long left, long right, long expected) =>
        Assert.That(DMath.Multiply(left, right), Is.EqualTo(expected));

    // The sums that leave the range: both ends, and one step past each. One step inside each end is a case of
    // Add_TwoLongs_IsTheirExactSum above, so the check cannot be a step too tight either way.
    [TestCase(long.MaxValue, 1L)]
    [TestCase(long.MaxValue, long.MaxValue)]
    [TestCase(long.MinValue, -1L)]
    [TestCase(long.MinValue, long.MinValue)]
    [TestCase(9 * ABillionBillion, ABillionBillion)]
    public void Add_ASumThatDoesNotFitInALong_ThrowsNamingAdd(long left, long right) =>
        Assert.That(
            () => DMath.Add(left, right),
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "DMath Add overflowed: the exact sum is outside the range a long holds."));

    [TestCase(long.MinValue, 1L)]
    [TestCase(long.MaxValue, -1L)]
    [TestCase(long.MinValue, long.MaxValue)]
    [TestCase(0L, long.MinValue)]
    public void Subtract_ADifferenceThatDoesNotFitInALong_ThrowsNamingSubtract(long left, long right) =>
        Assert.That(
            () => DMath.Subtract(left, right),
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "DMath Subtract overflowed: the exact difference is outside the range a long holds."));

    // 2^62 times two is exactly one step past the highest value, and the lowest value times -1 is exactly one
    // past it the other way: the two corners a product that only looks at its own high bits gets wrong.
    [TestCase(long.MaxValue, 2L)]
    [TestCase(1L << 62, 2L)]
    [TestCase(long.MinValue, -1L)]
    [TestCase(long.MinValue, long.MinValue)]
    [TestCase(ABillionBillion, 10L)]
    public void Multiply_AProductThatDoesNotFitInALong_ThrowsNamingMultiply(long left, long right) =>
        Assert.That(
            () => DMath.Multiply(left, right),
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "DMath Multiply overflowed: the exact product is outside the range a long holds."));

    // What the engine does all day: a price or a rate applied to an amount, where the result is a whole
    // number of minor units again.
    [TestCase(100L, RawOne, 100L)]
    [TestCase(100L, RawHalf, 50L)]
    [TestCase(100L, 2 * RawOne, 200L)]
    [TestCase(-100L, RawHalf, -50L)]
    [TestCase(100L, -RawHalf, -50L)]
    [TestCase(0L, long.MaxValue, 0L)]
    [TestCase(long.MaxValue, 0L, 0L)]
    [TestCase(long.MaxValue, RawOne, long.MaxValue)]
    [TestCase(long.MinValue, RawOne, long.MinValue)]
    public void Scale_AnAmountByARate_IsTheirExactProduct(long amount, long rateRaw, long expected) =>
        Assert.That(DMath.Scale(amount, Fixed64.FromRaw(rateRaw)), Is.EqualTo(expected));

    // A rate of a half turns every odd amount into a tie, and the neighbour below is even for some odd
    // amounts and odd for others, so these pin the owner's rule in both directions and in both signs.
    [TestCase(1L, 0L, "0 and 1")]
    [TestCase(3L, 2L, "1 and 2")]
    [TestCase(5L, 2L, "2 and 3")]
    [TestCase(7L, 4L, "3 and 4")]
    [TestCase(-1L, 0L, "-1 and 0")]
    [TestCase(-3L, -2L, "-2 and -1")]
    [TestCase(-5L, -2L, "-3 and -2")]
    [TestCase(-7L, -4L, "-4 and -3")]
    public void Scale_AnAmountThatLandsExactlyMidway_IsTheEvenNeighbour(
        long amount, long expected, string neighbours) =>
        Assert.That(
            DMath.Scale(amount, Fixed64.FromRaw(RawHalf)),
            Is.EqualTo(expected),
            $"midway between {neighbours}");

    // One step either side of a tie: not a tie any more, so the nearer whole number wins outright.
    [TestCase(RawHalf + 1, 1L)]
    [TestCase(RawHalf - 1, 0L)]
    [TestCase(-(RawHalf + 1), -1L)]
    [TestCase(-(RawHalf - 1), 0L)]
    public void Scale_AnAmountThatLandsNearlyMidway_IsTheNearerWholeNumber(long rateRaw, long expected) =>
        Assert.That(DMath.Scale(1L, Fixed64.FromRaw(rateRaw)), Is.EqualTo(expected));

    // The first two rates are a step above one, which is the smallest rate that can push an amount at the end
    // of the range out of it: the result overshoots by the amount's own magnitude divided by 2³², about two
    // billion units. The last three overshoot by far more - ten times a billion billion, and the square of a
    // value at either end.
    [TestCase(long.MaxValue, RawOne + 1)]
    [TestCase(long.MinValue, RawOne + 1)]
    [TestCase(ABillionBillion, 10 * RawOne)]
    [TestCase(long.MaxValue, long.MaxValue)]
    [TestCase(long.MinValue, long.MinValue)]
    public void Scale_AProductThatDoesNotFitInALong_ThrowsNamingScale(long amount, long rateRaw) =>
        Assert.That(
            () => DMath.Scale(amount, Fixed64.FromRaw(rateRaw)),
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "DMath Scale overflowed: the rounded product of the amount and the rate is outside the range a "
                + "long holds."));

    // The lowest value is one step further from zero than the highest, so a rate of exactly -1 is the one
    // rate that fits at one end and not at the other.
    [Test]
    public void Scale_TheEndsOfTheRangeByMinusOne_FitsAtOneEndAndThrowsAtTheOther() =>
        Assert.Multiple(() =>
        {
            Assert.That(DMath.Scale(long.MaxValue, Fixed64.FromRaw(-RawOne)), Is.EqualTo(long.MinValue + 1));
            Assert.That(
                () => DMath.Scale(long.MinValue, Fixed64.FromRaw(-RawOne)), Throws.TypeOf<OverflowException>());
        });

    // Every one of the four over the whole reference set, against an Int128 that holds every sum, difference
    // and product of two longs exactly: the cases above say what the rules are, and these say the rules hold
    // everywhere, the ends of the range included.
    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairs))]
    public void Add_TwoValues_IsTheirExactSumOrThrowsNamingAdd(long left, long right) =>
        Assert.That(() => DMath.Add(left, right), TheResultOf((Int128)left + right, "Add", "exact sum"));

    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairs))]
    public void Subtract_TwoValues_IsTheirExactDifferenceOrThrowsNamingSubtract(long left, long right) =>
        Assert.That(
            () => DMath.Subtract(left, right),
            TheResultOf((Int128)left - right, "Subtract", "exact difference"));

    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairs))]
    public void Multiply_TwoValues_IsTheirExactProductOrThrowsNamingMultiply(long left, long right) =>
        Assert.That(
            () => DMath.Multiply(left, right), TheResultOf((Int128)left * right, "Multiply", "exact product"));

    // Scaling an amount by a rate is the same arithmetic as a Fixed64 multiply over different units - a
    // product of two longs brought back from 2⁻⁶⁴ steps to 2⁻³² ones - so it is checked against the same
    // Int128 reference, written as floor-then-test-the-remainder rather than the shape DMath.Scale uses.
    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairs))]
    public void Scale_AnAmountByARate_IsTheProductRoundedHalfToEvenOrThrowsNamingScale(long amount, long rateRaw) =>
        Assert.That(
            () => DMath.Scale(amount, Fixed64.FromRaw(rateRaw)),
            TheResultOf(
                Fixed64Reference.ProductRoundedHalfToEven(amount, rateRaw),
                "Scale",
                "rounded product of the amount and the rate"));

    // goal.md's first economy-scale size: ten billion units at a million in minor units each, which is the
    // largest money total the engine promises and still exact.
    [Test]
    public void Multiply_TenBillionUnitsByAMillionInMinorUnits_IsABillionBillion()
    {
        const long units = 10_000_000_000;
        const long minorUnitsEach = 100_000_000;

        Assert.Multiple(() =>
        {
            Assert.That(DMath.Multiply(units, minorUnitsEach), Is.EqualTo(ABillionBillion));
            Assert.That(
                DMath.Multiply(units, minorUnitsEach), Is.EqualTo((long)((Int128)units * minorUnitsEach)));
        });
    }

    // goal.md's second: a sum of values reaching a billion billion. Added one at a time through the helper,
    // so every intermediate total is range-checked and not only the last one.
    [Test]
    public void Add_TenInstalmentsOfAHundredThousandTrillion_SumsToABillionBillion() =>
        Assert.That(
            SumThroughAdd(
                AHundredThousandTrillion,
                AHundredThousandTrillion,
                AHundredThousandTrillion,
                AHundredThousandTrillion,
                AHundredThousandTrillion,
                AHundredThousandTrillion,
                AHundredThousandTrillion,
                AHundredThousandTrillion,
                AHundredThousandTrillion,
                AHundredThousandTrillion),
            Is.EqualTo(ABillionBillion));

    // goal.md's third: a rate applied to an amount near a billion billion. A tax of 7% is not a rate Q32.32
    // holds exactly, so the reference says what the nearest step is and this is where rounding at economy
    // scale either holds or does not.
    [Test]
    public void Scale_AnAmountNearABillionBillionBySevenPercent_IsTheProductRoundedHalfToEven()
    {
        const long amount = ABillionBillion - 1;
        var sevenPercent = Fixed64.FromRaw(300_647_710);

        Assert.That(
            DMath.Scale(amount, sevenPercent),
            Is.EqualTo((long)Fixed64Reference.ProductRoundedHalfToEven(amount, sevenPercent.Raw)));
    }

    // The same amount at a rate of exactly a half, where it lands precisely between two minor units: the
    // owner's rule at economy scale, not only at the small values the cases above use.
    [Test]
    public void Scale_AnOddAmountNearABillionBillionByAHalf_IsTheEvenNeighbour() =>
        Assert.That(
            DMath.Scale(ABillionBillion - 1, Fixed64.FromRaw(RawHalf)), Is.EqualTo(ABillionBillion / 2));

    /// <summary>
    /// What a helper whose exact result in <paramref name="operation"/> is <paramref name="exact"/> must do:
    /// hold that result, or throw naming the operation and what it could not hold. An <see cref="Int128"/>
    /// holds every sum, difference and product of two <see cref="long"/>s exactly, so it answers both which
    /// result is right and whether there is one at all.
    /// </summary>
    private static IResolveConstraint TheResultOf(Int128 exact, string operation, string result) =>
        exact >= long.MinValue && exact <= long.MaxValue
            ? Is.EqualTo((long)exact)
            : Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                $"DMath {operation} overflowed: the {result} is outside the range a long holds.");

    // A treasury filled one instalment at a time, which is how a sim reaches a total this size: the fold is
    // here rather than in the test body, where a loop would hide which values were added.
    private static long SumThroughAdd(params long[] instalments)
    {
        var total = 0L;
        foreach (var instalment in instalments)
        {
            total = DMath.Add(total, instalment);
        }

        return total;
    }
}
