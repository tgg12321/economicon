// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class Fixed64MultiplyTests
{
    // A price times a count, a rate times an amount: the products the engine does all day, where the result
    // needs no rounding at all.
    [TestCase(2, 3, 6)]
    [TestCase(-2, 3, -6)]
    [TestCase(-2, -3, 6)]
    [TestCase(1, 0, 0)]
    public void Multiply_TwoWholeNumbers_IsTheirExactProduct(int left, int right, int expected)
    {
        Assert.That(((Fixed64)left * right).Raw, Is.EqualTo(((Fixed64)expected).Raw));
    }

    [Test]
    public void Multiply_AHalfByAWholeNumber_IsTheExactHalfOfIt()
    {
        var half = Fixed64.FromRaw(1L << 31);

        Assert.That((half * 6).Raw, Is.EqualTo(((Fixed64)3).Raw));
    }
    // The deliberate halves: a product whose discarded bits are exactly 2⁻³³, so the result sits midway
    // between two steps and the rule has to pick one. Half a step times an odd number is such a product, and
    // the neighbour below is even for some odd numbers and odd for others, so these pin the rule in both
    // directions, for a positive and for a negative result (goal.md, ties to the even neighbour).
    [TestCase(1, 0, "0 and 1")]
    [TestCase(3, 2, "1 and 2")]
    [TestCase(5, 2, "2 and 3")]
    [TestCase(7, 4, "3 and 4")]
    [TestCase(-1, 0, "-1 and 0")]
    [TestCase(-3, -2, "-2 and -1")]
    [TestCase(-5, -2, "-3 and -2")]
    [TestCase(-7, -4, "-4 and -3")]
    public void Multiply_AnExactHalfStep_IsTheEvenNeighbour(long oddRaw, long expectedRaw, string neighbours)
    {
        var halfSoTheProductTies = Fixed64.FromRaw(1L << 31);

        Assert.That(
            (halfSoTheProductTies * Fixed64.FromRaw(oddRaw)).Raw, Is.EqualTo(expectedRaw), $"midway between {neighbours}");
    }

    // One step either side of those halves: not a tie any more, so the nearest step wins outright and the
    // even neighbour has no say.
    [TestCase((1L << 31) + 1, 1)]
    [TestCase((1L << 31) - 1, 0)]
    [TestCase(-((1L << 31) + 1), -1)]
    [TestCase(-((1L << 31) - 1), 0)]
    public void Multiply_AFractionNotMidway_IsTheNearestStep(long leftRaw, long expectedRaw)
    {
        Assert.That(
            (Fixed64.FromRaw(leftRaw) * Fixed64.Epsilon).Raw, Is.EqualTo(expectedRaw));
    }

    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairs))]
    public void Multiply_TwoValues_IsTheirProductRoundedHalfToEvenOrThrowsNamingMultiply(long leftRaw, long rightRaw)
    {
        var left = Fixed64.FromRaw(leftRaw);
        var right = Fixed64.FromRaw(rightRaw);

        Assert.That(
            () => (left * right).Raw,
            Fixed64Reference.TheResultOf(Fixed64Reference.ProductRoundedHalfToEven(leftRaw, rightRaw), "multiply"));
    }
    // The range, from both ends inwards. Each of these two values is about 2⁶³ steps, so every product of
    // them is about 2⁹⁴ steps once the point is put back: nowhere near a value a Fixed64 holds.
    [TestCase(long.MaxValue, long.MaxValue)]
    [TestCase(long.MaxValue, long.MaxValue - 1)]
    [TestCase(long.MaxValue, long.MinValue)]
    [TestCase(long.MaxValue, long.MinValue + 1)]
    [TestCase(long.MinValue, long.MinValue)]
    [TestCase(long.MinValue, long.MinValue + 1)]
    [TestCase(long.MinValue + 1, long.MaxValue - 1)]
    public void Multiply_TwoValuesNearTheEnds_ThrowsNamingMultiply(long leftRaw, long rightRaw)
    {
        var left = Fixed64.FromRaw(leftRaw);
        var right = Fixed64.FromRaw(rightRaw);

        Assert.That(
            () => left * right,
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "Fixed64 multiply overflowed: the exact result is outside the range a Fixed64 holds."));
    }

    // One is the identity even at the ends, so the range check cannot be a step too tight.
    [TestCase(long.MaxValue)]
    [TestCase(long.MinValue)]
    public void Multiply_AValueAtAnEndByOne_IsThatValue(long raw)
    {
        Assert.That((Fixed64.FromRaw(raw) * Fixed64.One).Raw, Is.EqualTo(raw));
    }

    // The boundary itself: two times 2⁶² steps is exactly one step past the highest value, and two times one
    // step less than that is the largest product there is room for.
    [Test]
    public void Multiply_AProductOneStepPastAnEnd_ThrowsNamingMultiply()
    {
        var two = (Fixed64)2;

        Assert.Multiple(() =>
        {
            Assert.That(() => two * Fixed64.FromRaw(1L << 62), Throws.TypeOf<OverflowException>());
            Assert.That(() => two * Fixed64.FromRaw(-((1L << 62) + 1)), Throws.TypeOf<OverflowException>());
        });
    }

    [Test]
    public void Multiply_TheLargestProductsThatFit_AreExact()
    {
        var two = (Fixed64)2;

        Assert.Multiple(() =>
        {
            Assert.That((two * Fixed64.FromRaw((1L << 62) - 1)).Raw, Is.EqualTo(long.MaxValue - 1));
            Assert.That((two * Fixed64.FromRaw(-(1L << 62))).Raw, Is.EqualTo(long.MinValue));
        });
    }

    // The corner a multiply that checks its range before it rounds gets wrong: the product is exactly half a
    // step below the lowest value, and the lowest value is the even neighbour, so rounding reaches it and
    // there is nothing to throw about. 2⁶⁴ + 1 factors into these two, which is what puts the product there.
    [Test]
    public void Multiply_AProductHalfAStepPastTheLowestValue_RoundsToTheLowestValue()
    {
        var left = Fixed64.FromRaw(-(1L << 31) * 274177);
        var right = Fixed64.FromRaw(67280421310721);

        Assert.That((left * right).Raw, Is.EqualTo(long.MinValue));
    }
}
