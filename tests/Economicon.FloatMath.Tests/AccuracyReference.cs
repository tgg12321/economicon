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
    /// Last bits of its 320 the reference may be off by: every function is accurate to a relative 2^-295,
    /// which is 242 bits finer than a <c>double</c>'s last place.
    /// </summary>
    public const double Uncertainty = 1 << 24;

    /// <summary>
    /// The largest argument the exponential takes. A <c>double</c> overflows above exp(709.8) and vanishes
    /// below exp(-745.2), so this covers both edges with room to spare on either side.
    /// </summary>
    public const int LargestExponent = 1100;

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

    /// <summary>
    /// Every <c>double</c> of two to the 52 or more is a whole even number, so an exponent's parity is
    /// only there to be read below this.
    /// </summary>
    private const double SmallestWholeEvenExponent = 9007199254740992.0;

    private static void GuardUnitRange(double value, string name, string function)
    {
        GuardFinite(value, name);
        if (value < -1.0 || value > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                name, value, $"An {function} takes an argument between minus one and one.");
        }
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
