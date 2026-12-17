// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The reference's trigonometry, including the argument reduction that has to hold all the way to the
/// largest <c>double</c>. The expected values come from an arbitrary-precision decimal implementation
/// unrelated to this one, reducing each argument from its exact rational value.
/// </summary>
public class AccuracyReferenceTurningTests
{
    [Test]
    public void Pi_IsPiToMoreDigitsThanTheReferenceCarries()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Pi, Real.FromDecimalDigits(KnownValues.Pi)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.HalfPi, Real.FromDecimalDigits(KnownValues.HalfPi)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Sin_OfZero_IsExactlyZero()
    {
        Assert.That(AccuracyReference.Sin(0.0).IsZero, Is.True);
        Assert.That(AccuracyReference.Cos(0.0), Is.EqualTo(Real.One));
        Assert.That(AccuracyReference.Tan(0.0).IsZero, Is.True);
    }

    [Test]
    public void Sin_OfOne_IsTheSineOfOneRadian()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Sin(1.0), Real.FromDecimalDigits(KnownValues.SineOf1)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Cos(1.0), Real.FromDecimalDigits(KnownValues.CosineOf1)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Tan(1.0), Real.FromDecimalDigits(KnownValues.TangentOf1)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Sin_OfAHalf_IsTheSineOfHalfARadian()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Sin(0.5), Real.FromDecimalDigits(KnownValues.SineOfAHalf)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Cos(0.5), Real.FromDecimalDigits(KnownValues.CosineOfAHalf)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Cos_JustShortOfAQuarterTurn_KeepsEveryBitThroughTheCancellation()
    {
        // The nearest double to half pi: its cosine is 6.1e-17, which a reduction that merely subtracts a
        // rounded half pi would get wrong in every bit.
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Cos(KnownValues.NearlyHalfPi),
                Real.FromDecimalDigits(KnownValues.CosineOfNearlyHalfPi)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Sin(KnownValues.NearlyHalfPi),
                Real.FromDecimalDigits(KnownValues.SineOfNearlyHalfPi)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Tan(KnownValues.NearlyHalfPi),
                Real.FromDecimalDigits(KnownValues.TangentOfNearlyHalfPi)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Sin_OfTenToTheTwentySecond_MatchesTheValueReducedFromTheExactArgument()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Sin(1e22), Real.FromDecimalDigits(KnownValues.SineOf1e22)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Cos(1e22), Real.FromDecimalDigits(KnownValues.CosineOf1e22)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Sin_OfTwoToTheFiveHundredth_MatchesTheValueReducedFromTheExactArgument()
    {
        var argument = Real.One.ScaleByPowerOfTwo(500).ToDouble();

        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Sin(argument), Real.FromDecimalDigits(KnownValues.SineOfTwoTo500)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Cos(argument), Real.FromDecimalDigits(KnownValues.CosineOfTwoTo500)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Sin_OfTwoToTheThousandth_MatchesTheValueReducedFromTheExactArgument()
    {
        var argument = Real.One.ScaleByPowerOfTwo(1000).ToDouble();

        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Sin(argument), Real.FromDecimalDigits(KnownValues.SineOfTwoTo1000)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Cos(argument), Real.FromDecimalDigits(KnownValues.CosineOfTwoTo1000)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Sin_OfTenToTheThreeHundredAndEighth_MatchesTheValueReducedFromTheExactArgument()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Sin(1e308), Real.FromDecimalDigits(KnownValues.SineOf1e308)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Cos(1e308), Real.FromDecimalDigits(KnownValues.CosineOf1e308)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void Sin_OfTheLargestDouble_MatchesTheValueReducedFromTheExactArgument()
    {
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Sin(double.MaxValue),
                Real.FromDecimalDigits(KnownValues.SineOfTheLargestDouble)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Cos(double.MaxValue),
                Real.FromDecimalDigits(KnownValues.CosineOfTheLargestDouble)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Tan(double.MaxValue),
                Real.FromDecimalDigits(KnownValues.TangentOfTheLargestDouble)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [TestCase(1e-300)]
    [TestCase(0.25)]
    [TestCase(1.0)]
    [TestCase(3.0)]
    [TestCase(100.0)]
    [TestCase(1e16)]
    [TestCase(1e22)]
    [TestCase(1e100)]
    [TestCase(1.7976931348623157e308)]
    public void Sin_AndCos_SquareToOneAtEverySize(double argument)
    {
        var sine = AccuracyReference.Sin(argument);
        var cosine = AccuracyReference.Cos(argument);

        Assert.That(AccuracyReference.ErrorInLastBits((sine * sine) + (cosine * cosine), Real.One),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [TestCase(0.75)]
    [TestCase(123.456)]
    [TestCase(1e30)]
    public void Sin_OfANegativeArgument_IsTheNegativeOfTheSine(double argument)
    {
        Assert.That(AccuracyReference.Sin(-argument), Is.EqualTo(-AccuracyReference.Sin(argument)));
        Assert.That(AccuracyReference.Cos(-argument), Is.EqualTo(AccuracyReference.Cos(argument)));
        Assert.That(AccuracyReference.Tan(-argument), Is.EqualTo(-AccuracyReference.Tan(argument)));
    }

    [TestCase(0.0)]
    [TestCase(0.5)]
    [TestCase(-0.5)]
    [TestCase(0.7853981633974483)]
    public void QuarterTurns_OfAnArgumentInsideTheFirstQuarter_LeavesItUntouched(double argument)
    {
        var (quadrant, remainder) = AccuracyReference.QuarterTurns(argument);

        Assert.That(quadrant, Is.Zero);
        Assert.That(remainder, Is.EqualTo(Real.FromDouble(argument)));
    }

    [TestCase(1e22)]
    [TestCase(1e100)]
    [TestCase(1e308)]
    [TestCase(1.7976931348623157e308)]
    [TestCase(1.5707963267948966)]
    public void QuarterTurns_OfAnyArgument_LeavesARemainderInsideAQuarterTurn(double argument)
    {
        var (quadrant, remainder) = AccuracyReference.QuarterTurns(argument);

        Assert.That(quadrant, Is.InRange(0, 3));
        Assert.That(remainder.Abs(), Is.LessThanOrEqualTo(AccuracyReference.QuarterPi));
    }

    [Test]
    public void Sin_OfANotANumberOrInfiniteArgument_Refuses()
    {
        Assert.That(() => AccuracyReference.Sin(double.NaN), Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => AccuracyReference.Cos(double.NegativeInfinity),
            Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => AccuracyReference.Tan(double.PositiveInfinity),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }
}
