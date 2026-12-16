// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// What the seven <c>float</c> functions answer at the values IEEE 754-2019 section 9.2 and C Annex F name.
/// They mirror the <c>double</c> tests beside them, with the zeros, infinities, domain edges and overflow
/// points a <c>float</c> has instead of a <c>double</c>'s.
/// </summary>
public class SingleSpecialValueTests
{
    /// <summary>
    /// The one NaN every <c>float</c> function returns, whatever NaN the hardware would have produced
    /// (work/m2-decimal-math/progress.md, T7; the <c>double</c> one is assumption A3).
    /// </summary>
    private const uint TheNaN = 0xFFC00000;

    /// <summary>A NaN that signals, which the standard lets an operation quiet.</summary>
    private const uint ASignallingNaN = 0x7FA00000;

    [Test]
    public void Exp_OfZero_IsOne()
    {
        Assert.That(FMath.Exp(0.0f), Is.EqualTo(1.0f));
        Assert.That(FMath.Exp(-0.0f), Is.EqualTo(1.0f));
    }

    [Test]
    public void Exp_OfPositiveInfinity_IsPositiveInfinity() =>
        Assert.That(FMath.Exp(float.PositiveInfinity), Is.EqualTo(float.PositiveInfinity));

    [Test]
    public void Exp_OfNegativeInfinity_IsPositiveZero()
    {
        var answer = FMath.Exp(float.NegativeInfinity);

        Assert.That(answer, Is.EqualTo(0.0f));
        Assert.That(float.IsNegative(answer), Is.False);
    }

    [Test]
    public void Exp_AboveTheLargestArgumentWithAFiniteResult_IsPositiveInfinity()
    {
        // e^88.722839... is over the largest float; one last place below the argument still fits.
        Assert.That(FMath.Exp(88.72283172607422f), Is.EqualTo(3.402798519021476E+38f));
        Assert.That(FMath.Exp(88.72283935546875f), Is.EqualTo(float.PositiveInfinity));
        Assert.That(FMath.Exp(float.MaxValue), Is.EqualTo(float.PositiveInfinity));
    }

    [Test]
    public void Exp_BelowTheSmallestArgumentWithANonZeroResult_IsPositiveZero()
    {
        // e^-103.97207641601562 rounds to 2^-149, the smallest subnormal; one last place below it is zero.
        Assert.That(FMath.Exp(-103.97207641601562f), Is.EqualTo(float.Epsilon));
        Assert.That(FMath.Exp(-103.97208404541016f), Is.EqualTo(0.0f));
        Assert.That(FMath.Exp(float.MinValue), Is.EqualTo(0.0f));
        Assert.That(float.IsNegative(FMath.Exp(float.MinValue)), Is.False);
    }

    [Test]
    public void Exp_OfANaN_IsTheOneNaNTheLibraryReturns()
    {
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Exp(float.NaN)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Exp(BitConverter.UInt32BitsToSingle(ASignallingNaN))),
            Is.EqualTo(TheNaN));
    }

    [Test]
    public void Log_OfOne_IsPositiveZero()
    {
        Assert.That(FMath.Log(1.0f), Is.EqualTo(0.0f));
        Assert.That(float.IsNegative(FMath.Log(1.0f)), Is.False);
        Assert.That(FMath.Log10(1.0f), Is.EqualTo(0.0f));
        Assert.That(float.IsNegative(FMath.Log10(1.0f)), Is.False);
    }

    [Test]
    public void Log_OfZero_IsNegativeInfinity()
    {
        Assert.That(FMath.Log(0.0f), Is.EqualTo(float.NegativeInfinity));
        Assert.That(FMath.Log(-0.0f), Is.EqualTo(float.NegativeInfinity));
        Assert.That(FMath.Log10(0.0f), Is.EqualTo(float.NegativeInfinity));
        Assert.That(FMath.Log10(-0.0f), Is.EqualTo(float.NegativeInfinity));
    }

    [Test]
    public void Log_OfANegativeArgument_IsTheOneNaNTheLibraryReturns()
    {
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Log(-1.0f)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Log(float.NegativeInfinity)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Log10(-1.0f)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Log10(float.NegativeInfinity)), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Log_OfPositiveInfinity_IsPositiveInfinity()
    {
        Assert.That(FMath.Log(float.PositiveInfinity), Is.EqualTo(float.PositiveInfinity));
        Assert.That(FMath.Log10(float.PositiveInfinity), Is.EqualTo(float.PositiveInfinity));
    }

    [Test]
    public void Log_OfANaN_IsTheOneNaNTheLibraryReturns()
    {
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Log(float.NaN)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Log10(float.NaN)), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Log10_OfAPowerOfTen_IsTheWholeExponent()
    {
        Assert.That(FMath.Log10(10.0f), Is.EqualTo(1.0f));
        Assert.That(FMath.Log10(1000.0f), Is.EqualTo(3.0f));
        Assert.That(FMath.Log10(1E+10f), Is.EqualTo(10.0f));
    }

    [Test]
    public void Log_OfTheSmallestSubnormal_IsItsLogarithm()
    {
        // ln(2^-149) = -149 ln 2, and log10(2^-149) = -149 log10 2.
        Assert.That(FMath.Log(float.Epsilon), Is.EqualTo(-103.2789306640625f));
        Assert.That(FMath.Log10(float.Epsilon), Is.EqualTo(-44.85346984863281f));
    }

    [Test]
    public void Pow_OfAWholePowerOfTwo_IsExact()
    {
        Assert.That(FMath.Pow(2.0f, 3.0f), Is.EqualTo(8.0f));
        Assert.That(FMath.Pow(2.0f, -3.0f), Is.EqualTo(0.125f));
        Assert.That(FMath.Pow(10.0f, 10.0f), Is.EqualTo(1E+10f));
        Assert.That(FMath.Pow(0.5f, 149.0f), Is.EqualTo(float.Epsilon));
    }

    [Test]
    public void Pow_OfANegativeCubeRoot_IsTheOneNaNTheLibraryReturns() =>
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Pow(-8.0f, 1.0f / 3.0f)), Is.EqualTo(TheNaN));

    [TestCase(2.0f)]
    [TestCase(-2.0f)]
    [TestCase(0.0f)]
    [TestCase(-0.0f)]
    [TestCase(float.PositiveInfinity)]
    [TestCase(float.NegativeInfinity)]
    [TestCase(float.NaN)]
    public void Pow_ToAZeroExponent_IsOne(float x)
    {
        Assert.That(FMath.Pow(x, 0.0f), Is.EqualTo(1.0f));
        Assert.That(FMath.Pow(x, -0.0f), Is.EqualTo(1.0f));
    }

    [TestCase(2.0f)]
    [TestCase(float.PositiveInfinity)]
    [TestCase(float.NegativeInfinity)]
    [TestCase(float.NaN)]
    [TestCase(-3.4028235E+38f)]
    public void Pow_OfOne_IsOne(float y) => Assert.That(FMath.Pow(1.0f, y), Is.EqualTo(1.0f));

    [TestCase(-2.0f, 0.5f)]
    [TestCase(-2.0f, -0.5f)]
    [TestCase(-1.5f, 2.5f)]
    [TestCase(-1.401298464324817E-45f, 1.0000001f)]
    public void Pow_OfANegativeBaseToAnExponentBetweenTheWholeOnes_IsTheOneNaNTheLibraryReturns(float x, float y) =>
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Pow(x, y)), Is.EqualTo(TheNaN));

    [TestCase(float.NaN, 2.0f)]
    [TestCase(2.0f, float.NaN)]
    [TestCase(float.NaN, float.NaN)]
    [TestCase(float.NaN, float.PositiveInfinity)]
    public void Pow_OfANaN_IsTheOneNaNTheLibraryReturns(float x, float y) =>
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Pow(x, y)), Is.EqualTo(TheNaN));

    /// <summary>
    /// C Annex F.10.4.4: a zero base keeps its sign only where the exponent is an odd whole number, and a
    /// negative exponent turns the zero into an infinity of that same sign.
    /// </summary>
    [TestCase(0.0f, 3.0f, 0x00000000U)]
    [TestCase(-0.0f, 3.0f, 0x80000000U)]
    [TestCase(0.0f, 2.0f, 0x00000000U)]
    [TestCase(-0.0f, 2.0f, 0x00000000U)]
    [TestCase(-0.0f, 2.5f, 0x00000000U)]
    [TestCase(0.0f, -3.0f, 0x7F800000U)]
    [TestCase(-0.0f, -3.0f, 0xFF800000U)]
    [TestCase(-0.0f, -2.0f, 0x7F800000U)]
    [TestCase(-0.0f, -2.5f, 0x7F800000U)]
    [TestCase(-0.0f, -16777216.0f, 0x7F800000U)]
    public void Pow_OfAZeroBase_KeepsTheSignTheStandardGivesIt(float x, float y, uint expected) =>
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Pow(x, y)), Is.EqualTo(expected));

    /// <summary>
    /// C Annex F.10.4.4: an infinite base goes the same way a zero base does, with the two sides swapped.
    /// </summary>
    [TestCase(float.PositiveInfinity, 3.0f, 0x7F800000U)]
    [TestCase(float.NegativeInfinity, 3.0f, 0xFF800000U)]
    [TestCase(float.NegativeInfinity, 2.0f, 0x7F800000U)]
    [TestCase(float.NegativeInfinity, 2.5f, 0x7F800000U)]
    [TestCase(float.PositiveInfinity, -3.0f, 0x00000000U)]
    [TestCase(float.NegativeInfinity, -3.0f, 0x80000000U)]
    [TestCase(float.NegativeInfinity, -2.0f, 0x00000000U)]
    [TestCase(float.NegativeInfinity, -2.5f, 0x00000000U)]
    [TestCase(float.NegativeInfinity, -16777217.0f, 0x00000000U)]
    public void Pow_OfAnInfiniteBase_KeepsTheSignTheStandardGivesIt(float x, float y, uint expected) =>
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Pow(x, y)), Is.EqualTo(expected));

    /// <summary>
    /// C Annex F.10.4.4: an infinite exponent is decided by whether the base is inside or outside one, and a
    /// base of minus one, whose powers neither grow nor shrink, gives one.
    /// </summary>
    [TestCase(2.0f, float.PositiveInfinity, float.PositiveInfinity)]
    [TestCase(-2.0f, float.PositiveInfinity, float.PositiveInfinity)]
    [TestCase(0.5f, float.PositiveInfinity, 0.0f)]
    [TestCase(2.0f, float.NegativeInfinity, 0.0f)]
    [TestCase(0.5f, float.NegativeInfinity, float.PositiveInfinity)]
    [TestCase(0.0f, float.PositiveInfinity, 0.0f)]
    [TestCase(-0.0f, float.NegativeInfinity, float.PositiveInfinity)]
    [TestCase(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity)]
    [TestCase(float.NegativeInfinity, float.NegativeInfinity, 0.0f)]
    [TestCase(-1.0f, float.PositiveInfinity, 1.0f)]
    [TestCase(-1.0f, float.NegativeInfinity, 1.0f)]
    public void Pow_ToAnInfiniteExponent_IsWhatTheMagnitudeOfTheBaseGives(float x, float y, float expected)
    {
        var answer = FMath.Pow(x, y);

        Assert.That(answer, Is.EqualTo(expected));
        Assert.That(float.IsNegative(answer), Is.False);
    }

    [Test]
    public void Pow_OfANegativeBaseToAWholeExponent_KeepsTheSignOfAnOddPower()
    {
        Assert.That(FMath.Pow(-2.0f, 3.0f), Is.EqualTo(-8.0f));
        Assert.That(FMath.Pow(-2.0f, 2.0f), Is.EqualTo(4.0f));
        Assert.That(FMath.Pow(-2.0f, -3.0f), Is.EqualTo(-0.125f));
        Assert.That(FMath.Pow(-10.0f, 9.0f), Is.EqualTo(-1E+9f));
    }

    [Test]
    public void Pow_PastTheRangeOfAFiniteResult_IsInfiniteOrZero()
    {
        Assert.That(FMath.Pow(10.0f, 39.0f), Is.EqualTo(float.PositiveInfinity));
        Assert.That(FMath.Pow(10.0f, -46.0f), Is.EqualTo(0.0f));
        // A base one last place either side of one still runs off the end, given an exponent over 89
        // divided by that last place.
        Assert.That(FMath.Pow(1.0000001f, 1E+9f), Is.EqualTo(float.PositiveInfinity));
        Assert.That(FMath.Pow(0.99999994f, 1E+10f), Is.EqualTo(0.0f));
    }

    [Test]
    public void Sin_OfZero_KeepsTheSignOfTheArgument()
    {
        Assert.That(FMath.Sin(0.0f), Is.EqualTo(0.0f));
        Assert.That(float.IsNegative(FMath.Sin(0.0f)), Is.False);
        Assert.That(FMath.Sin(-0.0f), Is.EqualTo(0.0f));
        Assert.That(float.IsNegative(FMath.Sin(-0.0f)), Is.True);
    }

    [Test]
    public void Cos_OfZero_IsOne()
    {
        Assert.That(FMath.Cos(0.0f), Is.EqualTo(1.0f));
        Assert.That(FMath.Cos(-0.0f), Is.EqualTo(1.0f));
    }

    [TestCase(float.PositiveInfinity)]
    [TestCase(float.NegativeInfinity)]
    [TestCase(float.NaN)]
    public void Sin_OfAnInfinityOrANaN_IsTheOneNaNTheLibraryReturns(float x)
    {
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Sin(x)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Cos(x)), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Sin_OfASignallingNaN_IsTheOneNaNTheLibraryReturns()
    {
        var signalling = BitConverter.UInt32BitsToSingle(ASignallingNaN);

        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Sin(signalling)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Cos(signalling)), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Acos_OfOne_IsPositiveZero()
    {
        Assert.That(FMath.Acos(1.0f), Is.EqualTo(0.0f));
        Assert.That(float.IsNegative(FMath.Acos(1.0f)), Is.False);
    }

    [Test]
    public void Acos_AtTheEndsAndTheMiddleOfTheUnitRange_IsAQuarterOrAHalfTurn()
    {
        Assert.That(FMath.Acos(-1.0f), Is.EqualTo(3.1415927f));
        Assert.That(FMath.Acos(0.0f), Is.EqualTo(1.5707964f));
        Assert.That(FMath.Acos(-0.0f), Is.EqualTo(1.5707964f));
    }

    [Test]
    public void Acos_OutsideTheUnitRange_IsTheOneNaNTheLibraryReturns()
    {
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Acos(2.0f)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Acos(-2.0f)), Is.EqualTo(TheNaN));
        // One last place outside is outside.
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Acos(1.0000001f)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Acos(-1.0000001f)), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Acos_OfANaN_IsTheOneNaNTheLibraryReturns() =>
        Assert.That(BitConverter.SingleToUInt32Bits(FMath.Acos(float.NaN)), Is.EqualTo(TheNaN));
}
