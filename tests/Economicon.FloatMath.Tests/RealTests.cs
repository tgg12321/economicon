// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The arbitrary-precision binary floating point the accuracy reference is built on: every non-zero value is
/// a <see cref="BigInteger"/> significand of exactly <see cref="Real.Bits"/> significant bits times a power
/// of two. Tests compare against values a <c>double</c> holds exactly, so they need no second reference.
/// </summary>
public class RealTests
{
    [Test]
    public void FromDouble_OfAValueADoubleHoldsExactly_KeepsEveryBitOfIt()
    {
        var third = Real.FromDouble(1.0 / 3.0);

        // 1/3 rounded to a double is 6004799503160661 * 2^-54; the significand sits in Real's top 53 bits.
        Assert.That(third.Significand >> (Real.Bits - 53), Is.EqualTo(new BigInteger(6004799503160661L)));
        Assert.That(third.Exponent, Is.EqualTo(-54 - (Real.Bits - 53)));
    }

    [Test]
    public void FromDouble_OfZero_IsTheZeroValue()
    {
        Assert.That(Real.FromDouble(0.0).IsZero, Is.True);
        Assert.That(Real.FromDouble(-0.0).IsZero, Is.True);
        Assert.That(Real.Zero.IsZero, Is.True);
    }

    [Test]
    public void FromDouble_OfASubnormal_NormalizesItWithoutLosingBits()
    {
        var smallest = Real.FromDouble(double.Epsilon);

        Assert.That(smallest.ToDouble(), Is.EqualTo(double.Epsilon));
        Assert.That(smallest.Significand, Is.EqualTo(BigInteger.One << (Real.Bits - 1)));
        Assert.That(smallest.Exponent, Is.EqualTo(-1074 - (Real.Bits - 1)));
    }

    [Test]
    public void FromDouble_OfANotANumberOrInfinity_Refuses()
    {
        Assert.That(() => Real.FromDouble(double.NaN), Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => Real.FromDouble(double.PositiveInfinity), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Addition_OfValuesFarApartInSize_RoundsToTheNearestRepresentable()
    {
        var one = Real.One;
        var withinTheLastBits = one.ScaleByPowerOfTwo(-Real.Bits + 4);
        var belowTheLastBit = one.ScaleByPowerOfTwo(-Real.Bits - 4);

        Assert.That((one + withinTheLastBits).ToDouble(), Is.EqualTo(1.0), "no double can see it");
        Assert.That(((one + withinTheLastBits) - one).IsZero, Is.False, "the sum keeps the small addend");
        Assert.That(((one + belowTheLastBit) - one).IsZero, Is.True, "below the last bit it rounds away");
        Assert.That((one - one).IsZero, Is.True);
    }

    [Test]
    public void Addition_AndSubtraction_AgreeWithDoublesWhereADoubleIsExact()
    {
        var three = Real.FromDouble(3.0);
        var quarter = Real.FromDouble(0.25);

        Assert.That((three + quarter).ToDouble(), Is.EqualTo(3.25));
        Assert.That((three - quarter).ToDouble(), Is.EqualTo(2.75));
        Assert.That((-three).ToDouble(), Is.EqualTo(-3.0));
        Assert.That(three.Abs().ToDouble(), Is.EqualTo(3.0));
        Assert.That((-three).Abs().ToDouble(), Is.EqualTo(3.0));
    }

    [Test]
    public void Multiplication_OfExactValues_IsExact()
    {
        var a = Real.FromDouble(1.5);
        var b = Real.FromDouble(-4.0);

        Assert.That((a * b).ToDouble(), Is.EqualTo(-6.0));
        Assert.That((a * Real.Zero).IsZero, Is.True);
    }

    [Test]
    public void Division_OfOneByThree_ThenTimesThree_ReturnsToOneWithinItsLastBits()
    {
        var third = Real.One / Real.FromInteger(3);
        var back = third * Real.FromInteger(3);

        Assert.That(back.ToDouble(), Is.EqualTo(1.0));
        Assert.That((back - Real.One).Abs().CompareTo(Real.One.ScaleByPowerOfTwo(-Real.Bits + 2)),
            Is.LessThan(0));
    }

    [TestCase(1, 1)]
    [TestCase(-1, 1)]
    [TestCase(1, -1)]
    [TestCase(-1, -1)]
    public void Division_WithAnOddTruncatedQuotient_DoesNotCarryTheStickyBit(int leftSign, int rightSign)
    {
        var numerator = BigInteger.One << (Real.Bits - 1);
        var denominator = 9 * ((BigInteger.One << (Real.Bits - 4)) + 1);
        // Exact rational rounding gives this significand; incrementing the sticky bit rounds one too high.
        var expected = ((BigInteger.One << (Real.Bits + 3)) / 9) - 14;
        var quotient = Real.FromScaled(leftSign * numerator, 0) / Real.FromScaled(rightSign * denominator, 0);

        Assert.That(quotient, Is.EqualTo(Real.FromScaled(leftSign * rightSign * expected, -Real.Bits)));
    }

    [Test]
    public void Division_ByZero_Refuses()
    {
        Assert.That(() => Real.One / Real.Zero, Throws.TypeOf<DivideByZeroException>());
    }

    [Test]
    public void Sqrt_OfSquares_GivesTheRootBack()
    {
        Assert.That(Real.Sqrt(Real.FromInteger(144)).ToDouble(), Is.EqualTo(12.0));
        Assert.That(Real.Sqrt(Real.FromDouble(0.25)).ToDouble(), Is.EqualTo(0.5));
        Assert.That(Real.Sqrt(Real.Zero).IsZero, Is.True);
    }

    [Test]
    public void Sqrt_OfTwo_SquaresBackToTwoWithinItsLastBits()
    {
        var root = Real.Sqrt(Real.FromInteger(2));
        var square = root * root;

        Assert.That((square - Real.FromInteger(2)).Abs().CompareTo(Real.FromInteger(2).ScaleByPowerOfTwo(-Real.Bits + 2)),
            Is.LessThan(0));
    }

    [Test]
    public void Sqrt_WithAnOddTruncatedRoot_DoesNotCarryTheStickyBit()
    {
        var radicand = (BigInteger.One << (Real.Bits - 1)) + 8;
        // Comparing the squared rounding midpoints with the exact radicand gives this nearest root.
        var expected = BigInteger.Parse(
            "1510370917626229192656131765650051598258818640063025169853477724877920162725057355477940086285001",
            System.Globalization.CultureInfo.InvariantCulture);

        Assert.That(Real.Sqrt(Real.FromScaled(radicand, 0)), Is.EqualTo(Real.FromScaled(expected, -160)));
    }

    [Test]
    public void Sqrt_OfANegativeValue_Refuses()
    {
        Assert.That(() => Real.Sqrt(Real.FromInteger(-1)), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void CompareTo_OrdersAcrossSignsAndSizes()
    {
        var negative = Real.FromDouble(-2.0);
        var small = Real.FromDouble(0.5);
        var large = Real.FromDouble(8.0);

        Assert.That(negative.CompareTo(small), Is.LessThan(0));
        Assert.That(large.CompareTo(small), Is.GreaterThan(0));
        Assert.That(small.CompareTo(small), Is.Zero);
        Assert.That(Real.Zero.CompareTo(negative), Is.GreaterThan(0));
        Assert.That(negative.Sign, Is.EqualTo(-1));
        Assert.That(Real.Zero.Sign, Is.Zero);
    }

    [Test]
    public void ToDouble_OfAValueBeyondWhatADoubleHolds_SaturatesToInfinity()
    {
        var huge = Real.FromDouble(double.MaxValue).ScaleByPowerOfTwo(8);

        Assert.That(huge.ToDouble(), Is.EqualTo(double.PositiveInfinity));
        Assert.That((-huge).ToDouble(), Is.EqualTo(double.NegativeInfinity));
    }

    [Test]
    public void ToDouble_RoundsToNearestEven_AtTheEdgeOfWhatADoubleHolds()
    {
        var justAbove = Real.FromDouble(1.0) + Real.FromDouble(1.0).ScaleByPowerOfTwo(-53);

        // Exactly half a last place above 1.0: ties go to the even significand, which is 1.0 itself.
        Assert.That(justAbove.ToDouble(), Is.EqualTo(1.0));
        Assert.That((justAbove + Real.FromDouble(1.0).ScaleByPowerOfTwo(-60)).ToDouble(),
            Is.EqualTo(double.BitIncrement(1.0)));
    }

    [Test]
    public void FromDecimalDigits_OfAKnownDecimalValue_MatchesTheSameValueBuiltByHand()
    {
        var threeQuarters = Real.FromDecimalDigits("0.75");

        Assert.That(threeQuarters.ToDouble(), Is.EqualTo(0.75));
        Assert.That(Real.FromDecimalDigits("-2.5").ToDouble(), Is.EqualTo(-2.5));
        Assert.That(Real.FromDecimalDigits("12").ToDouble(), Is.EqualTo(12.0));
    }
}
