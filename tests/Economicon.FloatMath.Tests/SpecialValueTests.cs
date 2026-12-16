// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// What the functions answer at the values IEEE 754-2019 section 9.2 and C Annex F name: the zeros, the
/// infinities, a NaN argument, an argument outside the domain, and the edges where a result overflows or
/// underflows.
/// </summary>
public class SpecialValueTests
{
    /// <summary>
    /// The one NaN every function returns, whatever NaN the hardware would have produced
    /// (work/m2-decimal-math/progress.md, T1, assumption A3).
    /// </summary>
    private const ulong TheNaN = 0xFFF8000000000000;

    [Test]
    public void Exp_OfZero_IsOne()
    {
        Assert.That(FMath.Exp(0.0), Is.EqualTo(1.0));
        Assert.That(FMath.Exp(-0.0), Is.EqualTo(1.0));
    }

    [Test]
    public void Exp_OfPositiveInfinity_IsPositiveInfinity() =>
        Assert.That(FMath.Exp(double.PositiveInfinity), Is.EqualTo(double.PositiveInfinity));

    [Test]
    public void Exp_OfNegativeInfinity_IsPositiveZero()
    {
        var answer = FMath.Exp(double.NegativeInfinity);

        Assert.That(answer, Is.EqualTo(0.0));
        Assert.That(double.IsNegative(answer), Is.False);
    }

    [Test]
    public void Exp_AboveTheLargestArgumentWithAFiniteResult_IsPositiveInfinity()
    {
        // e^709.782712893383973... is the largest double; the next double up overflows.
        Assert.That(FMath.Exp(709.78271289338397), Is.EqualTo(1.7976931348622732E+308));
        Assert.That(FMath.Exp(709.7827128933841), Is.EqualTo(double.PositiveInfinity));
        Assert.That(FMath.Exp(double.MaxValue), Is.EqualTo(double.PositiveInfinity));
    }

    [Test]
    public void Exp_BelowTheSmallestArgumentWithANonZeroResult_IsPositiveZero()
    {
        // e^-745.1332191019411 is 2^-1074, the smallest subnormal; below -745.1332191019412 it rounds to zero.
        Assert.That(FMath.Exp(-745.1332191019411), Is.EqualTo(double.Epsilon));
        Assert.That(FMath.Exp(-745.1332191019412), Is.EqualTo(0.0));
        Assert.That(FMath.Exp(double.MinValue), Is.EqualTo(0.0));
        Assert.That(double.IsNegative(FMath.Exp(double.MinValue)), Is.False);
    }

    [Test]
    public void Exp_OfANaN_IsTheOneNaNTheLibraryReturns() =>
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Exp(double.NaN)), Is.EqualTo(TheNaN));

    [Test]
    public void Exp_OfASignallingNaN_IsTheOneNaNTheLibraryReturns()
    {
        var signalling = BitConverter.UInt64BitsToDouble(0x7FF4000000000000);

        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Exp(signalling)), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Log_OfOne_IsPositiveZero()
    {
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Log(1.0)), Is.EqualTo(0UL));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Log10(1.0)), Is.EqualTo(0UL));
    }

    [Test]
    public void Log_OfZero_IsNegativeInfinity()
    {
        Assert.That(FMath.Log(0.0), Is.EqualTo(double.NegativeInfinity));
        Assert.That(FMath.Log(-0.0), Is.EqualTo(double.NegativeInfinity));
        Assert.That(FMath.Log10(0.0), Is.EqualTo(double.NegativeInfinity));
        Assert.That(FMath.Log10(-0.0), Is.EqualTo(double.NegativeInfinity));
    }

    [Test]
    public void Log_OfANegativeArgument_IsTheOneNaNTheLibraryReturns()
    {
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Log(-1.0)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Log(double.NegativeInfinity)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Log10(-1.0)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Log10(double.NegativeInfinity)), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Log_OfPositiveInfinity_IsPositiveInfinity()
    {
        Assert.That(FMath.Log(double.PositiveInfinity), Is.EqualTo(double.PositiveInfinity));
        Assert.That(FMath.Log10(double.PositiveInfinity), Is.EqualTo(double.PositiveInfinity));
    }

    [Test]
    public void Log_OfANaN_IsTheOneNaNTheLibraryReturns()
    {
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Log(double.NaN)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Log10(double.NaN)), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Log10_OfAPowerOfTen_IsTheWholeExponent()
    {
        Assert.That(FMath.Log10(10.0), Is.EqualTo(1.0));
        Assert.That(FMath.Log10(1000.0), Is.EqualTo(3.0));
        Assert.That(FMath.Log10(1E+22), Is.EqualTo(22.0));
        Assert.That(FMath.Log10(1E-15), Is.EqualTo(-15.0));
    }

    [Test]
    public void Log_OfTheSmallestSubnormal_IsItsLogarithm()
    {
        // ln(2^-1074) = -1074 ln 2, and log10(2^-1074) = -1074 log10 2.
        Assert.That(FMath.Log(double.Epsilon), Is.EqualTo(-744.4400719213812));
        Assert.That(FMath.Log10(double.Epsilon), Is.EqualTo(-323.3062153431158));
    }

    [Test]
    public void Pow_OfAWholePowerOfTwo_IsExact()
    {
        Assert.That(FMath.Pow(2.0, 3.0), Is.EqualTo(8.0));
        Assert.That(FMath.Pow(2.0, -3.0), Is.EqualTo(0.125));
        Assert.That(FMath.Pow(10.0, 22.0), Is.EqualTo(1E+22));
        Assert.That(FMath.Pow(0.5, 1074.0), Is.EqualTo(double.Epsilon));
    }
}
