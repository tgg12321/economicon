// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The accuracy reference: the transcendental functions computed to 320 significant bits, 267 further than a
/// <c>double</c> carries, so the library's results can be measured against them. Test-only code, free to be
/// slow and to use whatever the runtime offers except the runtime's own mathematics, which is the very thing
/// under test.
/// </summary>
internal static partial class AccuracyReference
{
    /// <summary>
    /// Last bits of its 320 the reference may be off by: every function is accurate to a relative 2^-303,
    /// which is 250 bits finer than a <c>double</c>'s last place. The widest error measured over every
    /// comparison these tests make is 854 last bits; the bound leaves room for the power, where the
    /// exponential turns an exponent as large as 710 into that many times its argument's own error.
    /// </summary>
    public const double Uncertainty = 1 << 16;

    /// <summary>
    /// The largest argument the exponential takes. A <c>double</c> overflows above exp(709.8) and vanishes
    /// below exp(-745.2), so this covers both edges with room to spare on either side.
    /// </summary>
    public const int LargestExponent = 1100;

    /// <summary>
    /// Every <c>double</c> of two to the 52 or more is a whole even number, so an exponent's parity is
    /// only there to be read below this.
    /// </summary>
    private const double SmallestWholeEvenExponent = 9007199254740992.0;

    /// <summary>Significand bits a <c>double</c> stores past its leading one, and its smallest step.</summary>
    private const int DoubleStoredBits = 52;

    private const int SmallestDoubleExponent = -1074;

    /// <summary>The same two for a <c>float</c>.</summary>
    private const int SingleStoredBits = 23;

    private const int SmallestSingleExponent = -149;

    public static Real Exp(double x)
    {
        GuardFinite(x, nameof(x));
        return Exponential(Real.FromDouble(x));
    }

    public static Real Log(double x)
    {
        GuardFinite(x, nameof(x));
        if (x <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "A logarithm needs an argument above zero.");
        }

        return Logarithm(Real.FromDouble(x));
    }

    public static Real Log10(double x)
    {
        return Log(x) / Log10Constant;
    }

    public static Real Sin(double x)
    {
        var (quadrant, remainder) = QuarterTurns(x);
        return quadrant switch
        {
            0 => Sine(remainder),
            1 => Cosine(remainder),
            2 => -Sine(remainder),
            _ => -Cosine(remainder),
        };
    }

    public static Real Cos(double x)
    {
        var (quadrant, remainder) = QuarterTurns(x);
        return quadrant switch
        {
            0 => Cosine(remainder),
            1 => -Sine(remainder),
            2 => -Cosine(remainder),
            _ => Sine(remainder),
        };
    }

    /// <summary>
    /// The tangent as the ratio of the two. Near a pole the cosine is the reduction's own tiny remainder
    /// rather than a difference of two large values, so the ratio keeps its last bits there as well.
    /// </summary>
    public static Real Tan(double x) => Sin(x) / Cos(x);

    public static Real Asin(double x)
    {
        GuardUnitRange(x, nameof(x), "arc sine");
        if (x == 1.0 || x == -1.0)
        {
            return x > 0.0 ? HalfPi : -HalfPi;
        }

        var value = Real.FromDouble(x);
        return Arctangent(value / Real.Sqrt(Real.One - (value * value)));
    }

    /// <summary>
    /// The arc cosine by its half angle, not as a quarter turn less the arc sine: close to one the angle
    /// is tiny and that subtraction would spend every leading bit it has.
    /// </summary>
    public static Real Acos(double x)
    {
        GuardUnitRange(x, nameof(x), "arc cosine");
        if (x == 1.0 || x == -1.0)
        {
            return x > 0.0 ? Real.Zero : Pi;
        }

        var value = Real.FromDouble(x);
        return Arctangent(Real.Sqrt((Real.One - value) / (Real.One + value))).ScaleByPowerOfTwo(1);
    }

    public static Real Atan2(double y, double x)
    {
        GuardFinite(y, nameof(y));
        GuardFinite(x, nameof(x));
        if (y == 0.0 && x == 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(y), y, "The origin points in no direction.");
        }

        // On the axes the answer is a whole number of quarter turns, and a signed zero says which side of
        // the half turn the vector came round.
        if (x == 0.0)
        {
            return double.IsNegative(y) ? -HalfPi : HalfPi;
        }

        if (y == 0.0)
        {
            return x > 0.0 ? Real.Zero
                : double.IsNegative(y) ? -Pi : Pi;
        }

        var angle = Arctangent(Real.FromDouble(y) / Real.FromDouble(x));
        if (x > 0.0)
        {
            return angle;
        }

        return double.IsNegative(y) ? angle - Pi : angle + Pi;
    }

    public static Real Pow(double x, double y)
    {
        GuardFinite(x, nameof(x));
        GuardFinite(y, nameof(y));
        if (x == 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "A power needs a base away from zero.");
        }

        if (y == 0.0)
        {
            return Real.One;
        }

        var parityIsReadable = y > -SmallestWholeEvenExponent && y < SmallestWholeEvenExponent;
        if (x < 0.0 && parityIsReadable && y != (long)y)
        {
            throw new ArgumentOutOfRangeException(
                nameof(y), y, $"A negative base ({x}) rises only to a whole exponent.");
        }

        var size = Exponential(
            Real.FromDouble(y) * Logarithm(Real.FromDouble(x < 0.0 ? -x : x)));
        var negated = x < 0.0 && parityIsReadable && (((long)y) & 1L) != 0L;
        return negated ? -size : size;
    }

    /// <summary>
    /// How many of <paramref name="expected"/>'s last bits <paramref name="value"/> is away from it, the
    /// measure every accuracy test states its tolerance in.
    /// </summary>
    public static double ErrorInLastBits(Real value, Real expected)
    {
        if (expected.IsZero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(expected), "Last bits are counted against a non-zero value.");
        }

        return (value - expected).Abs().ScaleByPowerOfTwo(-expected.Exponent).ToDouble();
    }

    private static void GuardUnitRange(double value, string name, string function)
    {
        GuardFinite(value, name);
        if (value < -1.0 || value > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                name, value, $"An {function} takes an argument between minus one and one.");
        }
    }

    /// <summary>
    /// How far <paramref name="result"/> is from <paramref name="reference"/>, counted in the last places
    /// of a <c>double</c> at the reference's own size, signed so the direction shows. Exact everywhere a
    /// last place changes width: at the smallest doubles, where the step stops shrinking, and just under a
    /// power of two, where it is half what it is just over.
    /// </summary>
    public static Real ErrorInUlps(double result, Real reference) =>
        ErrorInLastPlaces(Real.FromDouble(result), reference, DoubleStoredBits, SmallestDoubleExponent);

    /// <inheritdoc cref="ErrorInUlps(double, Real)"/>
    public static Real ErrorInUlps(float result, Real reference) =>
        ErrorInLastPlaces(Real.FromSingle(result), reference, SingleStoredBits, SmallestSingleExponent);

    private static Real ErrorInLastPlaces(Real result, Real reference, int storedBits, int smallestExponent)
    {
        // The reference carries Real.Bits of significand, so its leading bit stands this far up; a last
        // place is that many bits below, until the smallest exponent, where every step is the same width.
        var leadingBit = reference.Exponent + Real.Bits - 1;
        var lastPlace = reference.IsZero ? smallestExponent : int.Max(leadingBit - storedBits, smallestExponent);
        return (result - reference).ScaleByPowerOfTwo(-lastPlace);
    }

    private static void GuardFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(
                name, value, "The reference answers for finite arguments; special values are the library's.");
        }
    }
}
