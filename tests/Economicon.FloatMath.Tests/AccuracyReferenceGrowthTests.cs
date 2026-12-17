// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The reference's exponential and logarithms, checked against constants computed elsewhere and against the
/// identities that tie them together.
/// </summary>
public class AccuracyReferenceGrowthTests
{
    [Test]
    public void Exp_OfOne_IsEulersNumber()
    {
        var error = AccuracyReference.ErrorInLastBits(
            AccuracyReference.Exp(1.0), Real.FromDecimalDigits(KnownValues.E));

        Assert.That(error, Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Exp_OfZero_IsExactlyOne()
    {
        Assert.That(AccuracyReference.Exp(0.0), Is.EqualTo(Real.One));
    }

    [Test]
    public void Exp_OfMinusOne_IsOneOverEulersNumber()
    {
        var error = AccuracyReference.ErrorInLastBits(
            AccuracyReference.Exp(-1.0), Real.FromDecimalDigits(KnownValues.OneOverE));

        Assert.That(error, Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [TestCase(709.0)]
    [TestCase(-745.0)]
    [TestCase(1100.0)]
    [TestCase(-1100.0)]
    [TestCase(1e-300)]
    public void Exp_AcrossTheRangeADoubleCanHold_StaysAccurateToItsLastBits(double argument)
    {
        // exp(x) = exp(x/2)^2 exercises the reduction and the series at a different place in the range.
        var whole = AccuracyReference.Exp(argument);
        var half = AccuracyReference.Exp(argument / 2.0);

        Assert.That(AccuracyReference.ErrorInLastBits(half * half, whole),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Log_OfTwo_IsTheNaturalLogarithmOfTwo()
    {
        var error = AccuracyReference.ErrorInLastBits(
            AccuracyReference.Log(2.0), Real.FromDecimalDigits(KnownValues.Log2));

        Assert.That(error, Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Log_OfTen_IsTheNaturalLogarithmOfTen()
    {
        var error = AccuracyReference.ErrorInLastBits(
            AccuracyReference.Log(10.0), Real.FromDecimalDigits(KnownValues.Log10));

        Assert.That(error, Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Log_OfOne_IsExactlyZero()
    {
        Assert.That(AccuracyReference.Log(1.0).IsZero, Is.True);
    }

    [Test]
    public void Log10_OfTwo_IsTheCommonLogarithmOfTwo()
    {
        var error = AccuracyReference.ErrorInLastBits(
            AccuracyReference.Log10(2.0), Real.FromDecimalDigits(KnownValues.Log10Of2));

        Assert.That(error, Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    // Only powers of ten a double holds exactly: no negative power of ten is one, 1e-12 included.
    [TestCase(1000.0, 3)]
    [TestCase(1e7, 7)]
    [TestCase(1e22, 22)]
    public void Log10_OfAWholePowerOfTen_IsThatPower(double argument, int power)
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Log10(argument), Real.FromInteger(power)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [TestCase(1e-308)]
    [TestCase(0.5)]
    [TestCase(1.9999999999999998)]
    [TestCase(3.0)]
    [TestCase(1e7)]
    [TestCase(1.7976931348623157e308)]
    public void Exp_OfLog_ReturnsTheArgument(double argument)
    {
        var logarithm = AccuracyReference.Log(argument);

        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Exponential(logarithm), Real.FromDouble(argument)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Exp_OfANotANumberOrInfiniteArgument_RefusesAndNamesTheArgument()
    {
        Assert.That(() => AccuracyReference.Exp(double.NaN),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("NaN"));
        Assert.That(() => AccuracyReference.Exp(double.PositiveInfinity),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Exp_OfAnArgumentBeyondWhatADoubleCanHold_RefusesAndNamesTheBound()
    {
        Assert.That(() => AccuracyReference.Exp(1101.0),
            Throws.TypeOf<ArgumentOutOfRangeException>()
                .With.Message.Contains("1101").And.Message.Contains("1100"));
    }

    [Test]
    public void Log_OfZeroOrANegativeArgument_RefusesAndNamesTheArgument()
    {
        Assert.That(() => AccuracyReference.Log(0.0),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("0"));
        Assert.That(() => AccuracyReference.Log(-2.0),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("-2"));
    }

    [Test]
    public void Log_OfANotANumberOrInfiniteArgument_Refuses()
    {
        Assert.That(() => AccuracyReference.Log(double.NaN), Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => AccuracyReference.Log(double.PositiveInfinity),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Log10_OfZero_Refuses()
    {
        Assert.That(() => AccuracyReference.Log10(0.0), Throws.TypeOf<ArgumentOutOfRangeException>());
    }
}
