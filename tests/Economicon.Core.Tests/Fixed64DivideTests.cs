// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class Fixed64DivideTests
{
    // An amount shared out, a total over a rate: the quotients the engine does all day, where the result needs
    // no rounding at all.
    [TestCase(6, 3, 2)]
    [TestCase(-6, 3, -2)]
    [TestCase(-6, -3, 2)]
    [TestCase(0, 5, 0)]
    public void Divide_TwoWholeNumbers_IsTheirExactQuotient(int left, int right, int expected)
    {
        Assert.That(((Fixed64)left / right).Raw, Is.EqualTo(((Fixed64)expected).Raw));
    }

    [Test]
    public void Divide_AWholeNumberByTwo_IsTheExactHalfOfIt()
    {
        Assert.That(((Fixed64)3 / 2).Raw, Is.EqualTo(3L << 31));
    }

    // The deliberate ties: an odd number of steps divided by two is a quotient exactly midway between two
    // steps, so the rule has to pick one. The neighbour below is even for some of these and odd for others, so
    // they pin the rule in both directions, for a positive and for a negative result (goal.md, ties to the even
    // neighbour).
    [TestCase(1, 0, "0 and 1")]
    [TestCase(3, 2, "1 and 2")]
    [TestCase(5, 2, "2 and 3")]
    [TestCase(7, 4, "3 and 4")]
    [TestCase(-1, 0, "-1 and 0")]
    [TestCase(-3, -2, "-2 and -1")]
    [TestCase(-5, -2, "-3 and -2")]
    [TestCase(-7, -4, "-4 and -3")]
    public void Divide_AQuotientExactlyMidway_IsTheEvenNeighbour(long oddRaw, long expectedRaw, string neighbours)
    {
        Assert.That(
            (Fixed64.FromRaw(oddRaw) / (Fixed64)2).Raw, Is.EqualTo(expectedRaw), $"midway between {neighbours}");
    }

    // A quarter and three quarters of a step: not a tie, so the nearest step wins outright and the even
    // neighbour has no say. Truncating would give the step below for every one of these, which is zero for
    // the quarters and one step too low for the rest.
    [TestCase(1, 0)]
    [TestCase(3, 1)]
    [TestCase(5, 1)]
    [TestCase(7, 2)]
    [TestCase(-1, 0)]
    [TestCase(-3, -1)]
    [TestCase(-7, -2)]
    public void Divide_AFractionNotMidway_IsTheNearestStep(long leftRaw, long expectedRaw)
    {
        Assert.That((Fixed64.FromRaw(leftRaw) / (Fixed64)4).Raw, Is.EqualTo(expectedRaw));
    }

    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairsWithNonZeroRight))]
    public void Divide_TwoValues_IsTheirQuotientRoundedHalfToEvenOrThrowsNamingDivide(long leftRaw, long rightRaw)
    {
        var left = Fixed64.FromRaw(leftRaw);
        var right = Fixed64.FromRaw(rightRaw);

        Assert.That(
            () => (left / right).Raw,
            Fixed64Reference.TheResultOf(Fixed64Reference.QuotientRoundedHalfToEven(leftRaw, rightRaw), "divide"));
    }

    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.Raws))]
    public void Divide_ByZero_ThrowsNamingDivide(long leftRaw)
    {
        Assert.That(
            () => Fixed64.FromRaw(leftRaw) / Fixed64.Zero,
            Throws.TypeOf<DivideByZeroException>().With.Message.EqualTo(
                "Fixed64 divide by zero: the divisor is zero."));
    }

    // One is the identity even at the ends, so the range check cannot be a step too tight.
    [TestCase(long.MaxValue)]
    [TestCase(long.MinValue)]
    public void Divide_AValueAtAnEndByOne_IsThatValue(long raw)
    {
        Assert.That((Fixed64.FromRaw(raw) / Fixed64.One).Raw, Is.EqualTo(raw));
    }

    // The boundary itself. 2⁶² steps over 2⁻¹ is a quotient of exactly 2⁶³ steps: one step past the highest
    // value, and exactly the lowest value when the sign is the other way. So the same magnitude must throw on
    // one side and be exact on the other, which a check written on the magnitude alone would get wrong.
    [Test]
    public void Divide_AQuotientOfExactlyTheLowestValue_IsThatValue()
    {
        var half = Fixed64.FromRaw(1L << 31);

        Assert.That((Fixed64.FromRaw(-(1L << 62)) / half).Raw, Is.EqualTo(long.MinValue));
    }

    [Test]
    public void Divide_AQuotientOneStepPastTheHighestValue_ThrowsNamingDivide()
    {
        var half = Fixed64.FromRaw(1L << 31);

        Assert.That(
            () => Fixed64.FromRaw(1L << 62) / half,
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "Fixed64 divide overflowed: the exact result is outside the range a Fixed64 holds."));
    }

    [Test]
    public void Divide_TheLargestQuotientThatFits_IsExact()
    {
        var half = Fixed64.FromRaw(1L << 31);

        Assert.That((Fixed64.FromRaw((1L << 62) - 1) / half).Raw, Is.EqualTo(long.MaxValue - 1));
    }

    // Dividing by a value far below one multiplies by a huge number, so these leave the range by a long way.
    [TestCase(long.MinValue, 1L)]
    [TestCase(long.MaxValue, 1L)]
    [TestCase(long.MinValue, -1L)]
    [TestCase(long.MaxValue, -1L)]
    [TestCase(long.MinValue + 1, 1L)]
    public void Divide_AQuotientFarPastAnEnd_ThrowsNamingDivide(long leftRaw, long rightRaw)
    {
        Assert.That(
            () => Fixed64.FromRaw(leftRaw) / Fixed64.FromRaw(rightRaw),
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "Fixed64 divide overflowed: the exact result is outside the range a Fixed64 holds."));
    }

    // Rounding carries this one up to exactly the highest value: the exact quotient is 2⁶³ - 1 - 1/(2³² - 1),
    // whose floor is two steps below the highest value and whose fraction is all but a sliver of a whole step.
    // A range check made before the rounding would pass it and then hold a value one step too low; one made a
    // step too tight would throw on it.
    [Test]
    public void Divide_AQuotientRoundingUpToTheHighestValue_IsThatValue()
    {
        var left = Fixed64.FromRaw(long.MaxValue - (1L << 31));
        var right = Fixed64.FromRaw((1L << 32) - 1);

        Assert.That((left / right).Raw, Is.EqualTo(long.MaxValue));
    }

    [Test]
    public void Divide_TheLowestValueByOneStep_ThrowsNamingDivide()
    {
        Assert.That(
            () => Fixed64.MinValue / Fixed64.Epsilon,
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "Fixed64 divide overflowed: the exact result is outside the range a Fixed64 holds."));
    }
}
