// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The reference's inverse trigonometry and power, checked against angles whose value is known
/// independently and against the identities that tie them to the forward functions.
/// </summary>
public class AccuracyReferenceInverseTests
{
    [Test]
    public void Asin_OfAHalf_IsASixthOfPi()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Asin(0.5), Real.FromDecimalDigits(KnownValues.SixthPi)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Acos_OfAHalf_IsAThirdOfPi()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Acos(0.5), Real.FromDecimalDigits(KnownValues.ThirdPi)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Asin_OfZero_IsExactlyZero()
    {
        Assert.That(AccuracyReference.Asin(0.0).IsZero, Is.True);
        Assert.That(AccuracyReference.Acos(1.0).IsZero, Is.True);
    }

    [Test]
    public void Asin_AtTheEndsOfItsRange_IsAQuarterTurn()
    {
        Assert.That(AccuracyReference.Asin(1.0), Is.EqualTo(AccuracyReference.HalfPi));
        Assert.That(AccuracyReference.Asin(-1.0), Is.EqualTo(-AccuracyReference.HalfPi));
        Assert.That(AccuracyReference.Acos(-1.0), Is.EqualTo(AccuracyReference.Pi));
    }

    [TestCase(-1.0)]
    [TestCase(-0.9999999999999999)]
    [TestCase(-0.25)]
    [TestCase(1e-300)]
    [TestCase(0.7071067811865476)]
    [TestCase(0.9999999999999999)]
    [TestCase(1.0)]
    public void Sin_OfAsin_ReturnsTheArgument(double argument)
    {
        var angle = AccuracyReference.Asin(argument);
        var back = AccuracyReference.Sine(angle);

        Assert.That(AccuracyReference.ErrorInLastBits(back, Real.FromDouble(argument)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [TestCase(-1.0)]
    [TestCase(-0.25)]
    [TestCase(0.0)]
    [TestCase(0.5)]
    [TestCase(0.9999999999999999)]
    public void Acos_PlusAsin_IsAQuarterTurn(double argument)
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Acos(argument) + AccuracyReference.Asin(argument),
                AccuracyReference.HalfPi),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Asin_OfAnArgumentOutsideTheUnitRange_RefusesAndNamesTheBound()
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => AccuracyReference.Asin(1.0000000000000002));

        Assert.That(refusal.Message, Does.Contain("1.0000000000000002").And.Contain("one"));
        Assert.That(() => AccuracyReference.Acos(-1.0000000000000002),
            Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => AccuracyReference.Asin(double.NaN), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Atan2_OfOneAndTwo_IsTheArctangentOfAHalf()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Atan2(1.0, 2.0), Real.FromDecimalDigits(KnownValues.ArcTangentOfAHalf)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Atan2_InEveryQuadrant_TurnsTheRightWay()
    {
        var eighth = AccuracyReference.QuarterPi;

        Assert.That(AccuracyReference.ErrorInLastBits(AccuracyReference.Atan2(1.0, 1.0), eighth),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Atan2(1.0, -1.0), AccuracyReference.Pi - eighth),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Atan2(-1.0, -1.0), eighth - AccuracyReference.Pi),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(AccuracyReference.Atan2(-1.0, 1.0), -eighth),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Atan2_OnTheAxes_IsAWholeNumberOfQuarterTurns()
    {
        Assert.That(AccuracyReference.Atan2(0.0, 1.0).IsZero, Is.True);
        Assert.That(AccuracyReference.Atan2(0.0, -1.0), Is.EqualTo(AccuracyReference.Pi));
        Assert.That(AccuracyReference.Atan2(-0.0, -1.0), Is.EqualTo(-AccuracyReference.Pi));
        Assert.That(AccuracyReference.Atan2(1.0, 0.0), Is.EqualTo(AccuracyReference.HalfPi));
        Assert.That(AccuracyReference.Atan2(-1.0, 0.0), Is.EqualTo(-AccuracyReference.HalfPi));
    }

    [Test]
    public void Atan2_OfTheOriginOrANotANumberArgument_Refuses()
    {
        Assert.That(() => AccuracyReference.Atan2(0.0, 0.0), Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => AccuracyReference.Atan2(0.0, double.NaN),
            Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => AccuracyReference.Atan2(double.PositiveInfinity, 1.0),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [TestCase(1e-30, 1e30)]
    [TestCase(1e30, 1e-30)]
    public void Atan2_OfVectorsFarApartInSize_StillTurnsTheRightWay(double y, double x)
    {
        var angle = AccuracyReference.Atan2(y, x);

        Assert.That(angle.Sign, Is.EqualTo(1));
        Assert.That(angle, Is.LessThan(AccuracyReference.HalfPi));
    }

    [Test]
    public void Pow_OfTwoToTheHalf_IsTheSquareRootOfTwo()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Pow(2.0, 0.5), Real.FromDecimalDigits(KnownValues.SquareRootOf2)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Pow_OfAWholeExponent_IsTheRepeatedProduct()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Pow(3.0, 4.0), Real.FromInteger(81)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Pow(10.0, -3.0), Real.One / Real.FromInteger(1000)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Pow_OfAnyBaseToZero_IsExactlyOne()
    {
        Assert.That(AccuracyReference.Pow(7.5, 0.0), Is.EqualTo(Real.One));
        Assert.That(AccuracyReference.Pow(-7.5, 0.0), Is.EqualTo(Real.One));
    }

    [TestCase(2.0, 10.5)]
    [TestCase(0.5, -10.5)]
    [TestCase(1e-12, 0.25)]
    [TestCase(1.0000000000000002, 1e15)]
    [TestCase(123.456, -3.75)]
    public void Pow_IsTheExponentialOfTheExponentTimesTheLogarithm(double x, double y)
    {
        var expected = AccuracyReference.Exponential(
            Real.FromDouble(y) * AccuracyReference.Logarithm(Real.FromDouble(x)));

        Assert.That(AccuracyReference.ErrorInLastBits(AccuracyReference.Pow(x, y), expected),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [TestCase(-2.0, 3.0, -8.0)]
    [TestCase(-2.0, 4.0, 16.0)]
    [TestCase(-2.0, -1.0, -0.5)]
    public void Pow_OfANegativeBaseToAWholeExponent_CarriesTheSignOfTheExponentsParity(
        double x, double y, double expected)
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Pow(x, y), Real.FromDouble(expected)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Pow_OfANegativeBaseToAFractionalExponent_RefusesAndNamesTheArgument()
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() => AccuracyReference.Pow(-2.0, 0.5));

        Assert.That(refusal.Message, Does.Contain("-2").And.Contain("0.5"));
    }

    [Test]
    public void Pow_OfZeroOrAResultBeyondWhatADoubleCanHold_RefusesAndNamesTheBound()
    {
        Assert.That(() => AccuracyReference.Pow(0.0, 2.0), Throws.TypeOf<ArgumentOutOfRangeException>());

        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() => AccuracyReference.Pow(10.0, 1000.0));

        Assert.That(refusal.Message, Does.Contain("1100"));
        Assert.That(() => AccuracyReference.Pow(double.NaN, 2.0),
            Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => AccuracyReference.Pow(2.0, double.PositiveInfinity),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }
}
