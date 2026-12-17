// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The reference answers over the whole span of arguments the <c>double</c> functions take, down to the
/// smallest value a <c>double</c> can hold, and says so plainly where it will not.
/// </summary>
public class AccuracyReferenceRangeTests
{
    [TestCase(5e-324)]
    [TestCase(2.2250738585072011e-308)]
    [TestCase(1e-300)]
    [TestCase(1.7976931348623157e308)]
    public void Log_AtTheEndsOfWhatADoubleHolds_ReturnsTheArgumentThroughTheExponential(double argument)
    {
        var back = AccuracyReference.Exponential(AccuracyReference.Log(argument));

        Assert.That(AccuracyReference.ErrorInLastBits(back, Real.FromDouble(argument)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [TestCase(5e-324)]
    [TestCase(1e-300)]
    public void Sin_OfTheSmallestDoubles_IsTheArgumentItself(double argument)
    {
        // Below a quarter turn the reduction leaves the argument alone, and the series' first term is it.
        Assert.That(AccuracyReference.ErrorInLastBits(
                AccuracyReference.Sin(argument), Real.FromDouble(argument)),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
        Assert.That(AccuracyReference.ErrorInLastBits(AccuracyReference.Cos(argument), Real.One),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [TestCase(5e-324, 0.5)]
    [TestCase(1.7976931348623157e308, 0.5)]
    [TestCase(5e-324, -0.25)]
    public void Pow_OfABaseAtTheEndsOfWhatADoubleHolds_AgreesWithSquareRoots(double x, double y)
    {
        // Square roots give an independent answer without repeating Pow's logarithm and exponential.
        var root = Real.Sqrt(Real.FromDouble(x));
        var expected = y == 0.5 ? root : Real.One / Real.Sqrt(root);

        Assert.That(AccuracyReference.ErrorInLastBits(AccuracyReference.Pow(x, y), expected),
            Is.LessThanOrEqualTo(AccuracyReference.Uncertainty));
    }

    [Test]
    public void ErrorInLastBits_AgainstZero_RefusesBecauseZeroHasNoLastBits()
    {
        Assert.That(() => AccuracyReference.ErrorInLastBits(Real.One, Real.Zero),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void QuarterTurns_OfANotANumberOrInfiniteArgument_Refuses()
    {
        Assert.That(() => AccuracyReference.QuarterTurns(double.NaN),
            Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => AccuracyReference.QuarterTurns(double.PositiveInfinity),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Acos_OfANotANumberArgument_Refuses()
    {
        Assert.That(() => AccuracyReference.Acos(double.NaN), Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => AccuracyReference.Atan2(double.NaN, 1.0),
            Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => AccuracyReference.Log10(double.NaN), Throws.TypeOf<ArgumentOutOfRangeException>());
    }
}
