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

    private static void GuardFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(
                name, value, "The reference answers for finite arguments; special values are the library's.");
        }
    }
}
