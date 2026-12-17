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

    [Test]
    public void Pow_OfANegativeCubeRoot_IsTheOneNaNTheLibraryReturns()
    {
        // A third is not a double, so the exponent nearest it is not a whole number and the power of a
        // negative base has no real value, however much it looks like a cube root.
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Pow(-8.0, 1.0 / 3.0)), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Pow_OfOneToANaN_IsOne() => Assert.That(FMath.Pow(1.0, double.NaN), Is.EqualTo(1.0));

    [Test]
    public void Pow_OfANaNToZero_IsOne()
    {
        Assert.That(FMath.Pow(double.NaN, 0.0), Is.EqualTo(1.0));
        Assert.That(FMath.Pow(double.NaN, -0.0), Is.EqualTo(1.0));
    }

    [TestCase(2.0)]
    [TestCase(-2.0)]
    [TestCase(0.0)]
    [TestCase(-0.0)]
    [TestCase(double.PositiveInfinity)]
    [TestCase(double.NegativeInfinity)]
    public void Pow_ToAZeroExponent_IsOne(double x)
    {
        Assert.That(FMath.Pow(x, 0.0), Is.EqualTo(1.0));
        Assert.That(FMath.Pow(x, -0.0), Is.EqualTo(1.0));
    }

    [TestCase(-2.0, 0.5)]
    [TestCase(-2.0, -0.5)]
    [TestCase(-1.5, 2.5)]
    [TestCase(-5e-324, 1.0000000000000002)]
    [TestCase(-1.7976931348623157E+308, 0.9999999999999999)]
    public void Pow_OfANegativeBaseToAnExponentBetweenTheWholeOnes_IsTheOneNaNTheLibraryReturns(double x, double y) =>
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Pow(x, y)), Is.EqualTo(TheNaN));

    [TestCase(double.NaN, 2.0)]
    [TestCase(2.0, double.NaN)]
    [TestCase(double.NaN, double.NaN)]
    [TestCase(double.NaN, double.PositiveInfinity)]
    public void Pow_OfANaN_IsTheOneNaNTheLibraryReturns(double x, double y) =>
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Pow(x, y)), Is.EqualTo(TheNaN));

    /// <summary>
    /// C Annex F.10.4.4: a zero base keeps its sign only where the exponent is an odd whole number, and a
    /// negative exponent turns the zero into an infinity of that same sign.
    /// </summary>
    [TestCase(0.0, 3.0, 0x0000000000000000UL)]
    [TestCase(-0.0, 3.0, 0x8000000000000000UL)]
    [TestCase(0.0, 2.0, 0x0000000000000000UL)]
    [TestCase(-0.0, 2.0, 0x0000000000000000UL)]
    [TestCase(-0.0, 2.5, 0x0000000000000000UL)]
    [TestCase(0.0, -3.0, 0x7FF0000000000000UL)]
    [TestCase(-0.0, -3.0, 0xFFF0000000000000UL)]
    [TestCase(-0.0, -2.0, 0x7FF0000000000000UL)]
    [TestCase(-0.0, -2.5, 0x7FF0000000000000UL)]
    [TestCase(-0.0, -9007199254740992.0, 0x7FF0000000000000UL)]
    public void Pow_OfAZeroBase_KeepsTheSignTheStandardGivesIt(double x, double y, ulong expected) =>
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Pow(x, y)), Is.EqualTo(expected));

    /// <summary>
    /// C Annex F.10.4.4: an infinite base goes the same way a zero base does, with the two sides swapped.
    /// </summary>
    [TestCase(double.PositiveInfinity, 3.0, 0x7FF0000000000000UL)]
    [TestCase(double.NegativeInfinity, 3.0, 0xFFF0000000000000UL)]
    [TestCase(double.NegativeInfinity, 2.0, 0x7FF0000000000000UL)]
    [TestCase(double.NegativeInfinity, 2.5, 0x7FF0000000000000UL)]
    [TestCase(double.PositiveInfinity, -3.0, 0x0000000000000000UL)]
    [TestCase(double.NegativeInfinity, -3.0, 0x8000000000000000UL)]
    [TestCase(double.NegativeInfinity, -2.0, 0x0000000000000000UL)]
    [TestCase(double.NegativeInfinity, -2.5, 0x0000000000000000UL)]
    [TestCase(double.NegativeInfinity, -9007199254740993.0, 0x0000000000000000UL)]
    public void Pow_OfAnInfiniteBase_KeepsTheSignTheStandardGivesIt(double x, double y, ulong expected) =>
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Pow(x, y)), Is.EqualTo(expected));

    /// <summary>
    /// C Annex F.10.4.4: an infinite exponent is decided by whether the base is inside or outside one, and a
    /// base of minus one, whose powers neither grow nor shrink, gives one.
    /// </summary>
    [TestCase(2.0, double.PositiveInfinity, double.PositiveInfinity)]
    [TestCase(-2.0, double.PositiveInfinity, double.PositiveInfinity)]
    [TestCase(0.5, double.PositiveInfinity, 0.0)]
    [TestCase(-0.5, double.PositiveInfinity, 0.0)]
    [TestCase(2.0, double.NegativeInfinity, 0.0)]
    [TestCase(0.5, double.NegativeInfinity, double.PositiveInfinity)]
    [TestCase(0.0, double.PositiveInfinity, 0.0)]
    [TestCase(-0.0, double.NegativeInfinity, double.PositiveInfinity)]
    [TestCase(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity)]
    [TestCase(double.NegativeInfinity, double.NegativeInfinity, 0.0)]
    [TestCase(-1.0, double.PositiveInfinity, 1.0)]
    [TestCase(-1.0, double.NegativeInfinity, 1.0)]
    public void Pow_ToAnInfiniteExponent_IsWhatTheMagnitudeOfTheBaseGives(double x, double y, double expected)
    {
        var answer = FMath.Pow(x, y);

        Assert.That(answer, Is.EqualTo(expected));
        Assert.That(double.IsNegative(answer), Is.False);
    }

    [TestCase(1.0, 2.0)]
    [TestCase(1.0, double.PositiveInfinity)]
    [TestCase(1.0, double.NegativeInfinity)]
    [TestCase(1.0, -1.7976931348623157E+308)]
    public void Pow_OfOne_IsOne(double x, double y) => Assert.That(FMath.Pow(x, y), Is.EqualTo(1.0));

    [Test]
    public void Pow_OfANegativeBaseToAWholeExponent_KeepsTheSignOfAnOddPower()
    {
        Assert.That(FMath.Pow(-2.0, 3.0), Is.EqualTo(-8.0));
        Assert.That(FMath.Pow(-2.0, 2.0), Is.EqualTo(4.0));
        Assert.That(FMath.Pow(-2.0, -3.0), Is.EqualTo(-0.125));
        Assert.That(FMath.Pow(-10.0, 21.0), Is.EqualTo(-1E+21));
    }

    [Test]
    public void Pow_PastTheRangeOfAFiniteResult_IsInfiniteOrZero()
    {
        Assert.That(FMath.Pow(10.0, 309.0), Is.EqualTo(double.PositiveInfinity));
        Assert.That(FMath.Pow(10.0, -324.0), Is.EqualTo(0.0));
        // A base one last place over one still overflows, given an exponent over 710 / 2^-52.
        Assert.That(FMath.Pow(1.0000000000000002, 1E+19), Is.EqualTo(double.PositiveInfinity));
        Assert.That(FMath.Pow(0.9999999999999999, 1E+19), Is.EqualTo(0.0));
    }
    [Test]
    public void Sin_OfZero_KeepsTheSignOfTheArgument()
    {
        Assert.That(FMath.Sin(0.0), Is.EqualTo(0.0));
        Assert.That(double.IsNegative(FMath.Sin(0.0)), Is.False);
        Assert.That(FMath.Sin(-0.0), Is.EqualTo(0.0));
        Assert.That(double.IsNegative(FMath.Sin(-0.0)), Is.True);
    }

    [Test]
    public void Tan_OfZero_KeepsTheSignOfTheArgument()
    {
        Assert.That(FMath.Tan(0.0), Is.EqualTo(0.0));
        Assert.That(double.IsNegative(FMath.Tan(0.0)), Is.False);
        Assert.That(FMath.Tan(-0.0), Is.EqualTo(0.0));
        Assert.That(double.IsNegative(FMath.Tan(-0.0)), Is.True);
    }

    [Test]
    public void Cos_OfZero_IsOne()
    {
        Assert.That(FMath.Cos(0.0), Is.EqualTo(1.0));
        Assert.That(FMath.Cos(-0.0), Is.EqualTo(1.0));
    }

    [Test]
    public void SinCos_OfZero_IsTheSineAndCosineOfZero()
    {
        var (sine, cosine) = FMath.SinCos(-0.0);

        Assert.That(sine, Is.EqualTo(0.0));
        Assert.That(double.IsNegative(sine), Is.True);
        Assert.That(cosine, Is.EqualTo(1.0));
    }

    [TestCase(double.PositiveInfinity)]
    [TestCase(double.NegativeInfinity)]
    [TestCase(double.NaN)]
    public void Sin_OfAnInfinityOrANaN_IsTheOneNaNTheLibraryReturns(double x)
    {
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Sin(x)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Cos(x)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Tan(x)), Is.EqualTo(TheNaN));

        var (sine, cosine) = FMath.SinCos(x);

        Assert.That(BitConverter.DoubleToUInt64Bits(sine), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(cosine), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Sin_OfASignallingNaN_IsTheOneNaNTheLibraryReturns()
    {
        var signalling = BitConverter.UInt64BitsToDouble(0x7FF4000000000000);

        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Sin(signalling)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Cos(signalling)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Tan(signalling)), Is.EqualTo(TheNaN));
    }

    /// <summary>
    /// No double sits on a pole of the tangent, so every tangent is a finite number: the nearest double to a
    /// quarter turn still leaves the reduction a sixteenth of a last place to work with, and a double holds
    /// the tangent of that angle with room to spare.
    /// </summary>
    [TestCase(1.5707963267948966)]
    [TestCase(-1.5707963267948966)]
    [TestCase(4.71238898038469)]
    [TestCase(5.319372648326541e255)]
    public void Tan_AtTheAngleNearestAPole_IsAFiniteNumber(double x)
    {
        var answer = FMath.Tan(x);

        Assert.That(double.IsFinite(answer), Is.True);
        Assert.That(answer, Is.Not.EqualTo(0.0));
    }

    [Test]
    public void Asin_OutsideTheUnitRange_IsTheOneNaNTheLibraryReturns()
    {
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Asin(2.0)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Asin(-2.0)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Acos(2.0)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Acos(-2.0)), Is.EqualTo(TheNaN));
        // One last place outside is outside.
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Asin(1.0000000000000002)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Acos(-1.0000000000000002)), Is.EqualTo(TheNaN));
    }

    [Test]
    public void Asin_OfZero_KeepsTheSignOfTheArgument()
    {
        Assert.That(FMath.Asin(0.0), Is.EqualTo(0.0));
        Assert.That(double.IsNegative(FMath.Asin(0.0)), Is.False);
        Assert.That(FMath.Asin(-0.0), Is.EqualTo(0.0));
        Assert.That(double.IsNegative(FMath.Asin(-0.0)), Is.True);
    }

    [Test]
    public void Acos_OfOne_IsPositiveZero()
    {
        Assert.That(FMath.Acos(1.0), Is.EqualTo(0.0));
        Assert.That(double.IsNegative(FMath.Acos(1.0)), Is.False);
    }

    [Test]
    public void Asin_AtTheEndsOfTheUnitRange_IsAQuarterTurn()
    {
        Assert.That(FMath.Asin(1.0), Is.EqualTo(1.5707963267948966));
        Assert.That(FMath.Asin(-1.0), Is.EqualTo(-1.5707963267948966));
        Assert.That(FMath.Acos(-1.0), Is.EqualTo(3.141592653589793));
        Assert.That(FMath.Acos(0.0), Is.EqualTo(1.5707963267948966));
        Assert.That(FMath.Acos(-0.0), Is.EqualTo(1.5707963267948966));
    }

    [Test]
    public void Atan2_AlongTheNegativeBreadth_IsHalfATurnWithTheSignOfTheHeight()
    {
        Assert.That(FMath.Atan2(0.0, -0.0), Is.EqualTo(3.141592653589793));
        Assert.That(FMath.Atan2(-0.0, -0.0), Is.EqualTo(-3.141592653589793));
        Assert.That(FMath.Atan2(0.0, -1.0), Is.EqualTo(3.141592653589793));
        Assert.That(FMath.Atan2(-0.0, -1.0), Is.EqualTo(-3.141592653589793));
    }

    [Test]
    public void Atan2_AlongThePositiveBreadth_IsZeroWithTheSignOfTheHeight()
    {
        Assert.That(FMath.Atan2(0.0, 0.0), Is.EqualTo(0.0));
        Assert.That(double.IsNegative(FMath.Atan2(0.0, 0.0)), Is.False);
        Assert.That(FMath.Atan2(-0.0, 0.0), Is.EqualTo(0.0));
        Assert.That(double.IsNegative(FMath.Atan2(-0.0, 0.0)), Is.True);
        Assert.That(double.IsNegative(FMath.Atan2(-0.0, 1.0)), Is.True);
    }

    /// <summary>
    /// The quarter turns an infinite leg points at, as the C standard's Annex F names them: a quarter turn
    /// along the height, an eighth or three eighths of a turn on the diagonals, nothing or half a turn along
    /// the breadth, each carrying the signs of the two legs.
    /// </summary>
    [TestCase(double.PositiveInfinity, double.PositiveInfinity, 0.7853981633974483)]
    [TestCase(double.NegativeInfinity, double.PositiveInfinity, -0.7853981633974483)]
    [TestCase(double.PositiveInfinity, double.NegativeInfinity, 2.356194490192345)]
    [TestCase(double.NegativeInfinity, double.NegativeInfinity, -2.356194490192345)]
    [TestCase(double.PositiveInfinity, 1.0, 1.5707963267948966)]
    [TestCase(double.NegativeInfinity, -1.0, -1.5707963267948966)]
    [TestCase(double.PositiveInfinity, 0.0, 1.5707963267948966)]
    [TestCase(1.0, double.PositiveInfinity, 0.0)]
    [TestCase(-1.0, double.PositiveInfinity, -0.0)]
    [TestCase(1.0, double.NegativeInfinity, 3.141592653589793)]
    [TestCase(-1.0, double.NegativeInfinity, -3.141592653589793)]
    public void Atan2_OfAnInfiniteLeg_IsTheQuarterTurnItPointsAt(double y, double x, double expected)
    {
        var answer = FMath.Atan2(y, x);

        Assert.That(answer, Is.EqualTo(expected));
        Assert.That(double.IsNegative(answer), Is.EqualTo(double.IsNegative(expected)));
    }

    [Test]
    public void Asin_OfANaN_IsTheOneNaNTheLibraryReturns()
    {
        var signalling = BitConverter.UInt64BitsToDouble(0x7FF4000000000000);

        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Asin(double.NaN)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Acos(double.NaN)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Asin(signalling)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Acos(signalling)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Atan2(double.NaN, 1.0)), Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Atan2(1.0, double.NaN)), Is.EqualTo(TheNaN));
        Assert.That(
            BitConverter.DoubleToUInt64Bits(FMath.Atan2(double.PositiveInfinity, double.NaN)),
            Is.EqualTo(TheNaN));
        Assert.That(BitConverter.DoubleToUInt64Bits(FMath.Atan2(signalling, 1.0)), Is.EqualTo(TheNaN));
    }
}
