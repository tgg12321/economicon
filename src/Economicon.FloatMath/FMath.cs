// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.FloatMath;

/// <summary>
/// Floating-point functions that answer the same bits on every machine. Each is built from IEEE 754 addition,
/// subtraction, multiplication, division and comparison in the order the source writes them, with no fused
/// multiply-add, no hardware function, no vector instruction and no table a run computes, so a processor's
/// own library never reaches a result (work/m2-decimal-math/goal.md).
/// </summary>
public static partial class FMath
{
    /// <summary>
    /// The one NaN every function here returns, whatever NaN the hardware would have produced: the functions
    /// detect the case and return this constant rather than letting an operation's own NaN through
    /// (work/m2-decimal-math/questions.md, assumption A3).
    /// </summary>
    private const double NotANumber = double.NaN;

    /// <summary>
    /// ln 2 as the sum of two doubles. The high part's low 21 bits are zero, leaving it 32 significant bits,
    /// so its product with any whole number the reductions reach (at most 1076, eleven bits) is exact.
    /// </summary>
    private const double Ln2High = 0.6931471803691238;

    /// <summary>What <see cref="Ln2High"/> leaves out, to a further 53 bits.</summary>
    private const double Ln2Low = 1.9082149292705877E-10;

    /// <summary>1 / ln 2, for the whole number of doublings an exponent's argument holds.</summary>
    private const double OneOverLn2 = 1.4426950408889634;

    /// <summary>
    /// e raised to <paramref name="x"/>. The argument is split into a whole number of doublings and a
    /// remainder under half of ln 2, and the remainder goes through the series below.
    /// </summary>
    public static double Exp(double x)
    {
        if (double.IsNaN(x))
        {
            return NotANumber;
        }

        // ln of the largest double is 709.79, and 2^-1074, the smallest there is, is e^-744.44; past -745.14
        // the result rounds to zero. Outside these the scaling at the end has no exponent left to use.
        if (x > 710.0)
        {
            return double.PositiveInfinity;
        }

        if (x < -746.0)
        {
            return 0.0;
        }

        var doublings = (int)((x * OneOverLn2) + (x >= 0.0 ? 0.5 : -0.5));
        var whole = (double)doublings;
        // Subtracting the high part is exact: the two are within a factor of two of each other, so no bit of
        // x is lost. The low part stays out of the remainder until the final sum, where it still counts.
        var high = x - (whole * Ln2High);
        var low = whole * Ln2Low;
        var remainder = high - low;
        var tail = remainder * remainder * Polynomial(ExponentialSeries, 0, remainder);
        // e^remainder as one plus the rest, smallest part first. Adding the one is the only rounding here
        // that costs a whole last place, because every part after it is at most 0.42 of the result.
        var factor = 1.0 + (high + (tail - low));
        return ScaleByPowerOfTwo(factor, doublings);
    }

    /// <summary>
    /// e^r - 1 - r over r², the Taylor series of the exponential from its third term: 1/(k+2)! for k = 0 to
    /// 12. The first term left out is r^15/15!, which over the whole reduction interval (|r| at most half of
    /// ln 2) stays under 2^-62 of e^r, well inside the rounding of the final sum.
    /// </summary>
    /// <remarks>
    /// Read once per call and never written, which is why a field holds it rather than a
    /// <see cref="ReadOnlySpan{T}"/> property: the compiler only lays a span of constants out in the assembly
    /// for single-byte types, and for a span of <see cref="double"/> it hands out a fresh array on every call,
    /// which <c>AllocationTests</c> caught at 72 bytes a call. The field is an
    /// <see cref="ImmutableArray{T}"/> because a static array's elements can be changed through it, which
    /// ECON0102 reports: this one is a constant, and the wrapper is what says so.
    /// </remarks>
    private static readonly ImmutableArray<double> ExponentialSeries =
    [
        0.5,
        0.16666666666666666,
        0.041666666666666664,
        0.008333333333333333,
        0.001388888888888889,
        0.0001984126984126984,
        2.48015873015873E-05,
        2.7557319223985893E-06,
        2.755731922398589E-07,
        2.505210838544172E-08,
        2.08767569878681E-09,
        1.6059043836821613E-10,
        1.1470745597729725E-11,
    ];

    /// <summary>
    /// The polynomial whose coefficients are <paramref name="series"/> from <paramref name="firstTerm"/> on,
    /// lowest power first, at <paramref name="at"/>. Horner's rule: one multiplication and one addition per
    /// term, in that order, so every machine folds the terms the same way. Starting past the first term lets
    /// a caller that needs more precision than a double carry the leading coefficients itself.
    /// </summary>
    private static double Polynomial(ImmutableArray<double> series, int firstTerm, double at)
    {
        var sum = series[^1];
        for (var term = series.Length - 2; term >= firstTerm; term--)
        {
            sum = (sum * at) + series[term];
        }

        return sum;
    }

    /// <summary>
    /// <paramref name="factor"/> times 2^<paramref name="exponent"/>, rounded once. Where the result is
    /// subnormal the first multiplication only moves the exponent of a normal number, which is exact, so the
    /// second one is what rounds; a double rounding there would cost a last place at the bottom of the range.
    /// </summary>
    private static double ScaleByPowerOfTwo(double factor, int exponent)
    {
        if (exponent < -1021)
        {
            return factor * PowerOfTwo(exponent + 1022) * PowerOfTwo(-1022);
        }

        if (exponent > 1023)
        {
            return factor * PowerOfTwo(1023) * 2.0;
        }

        return factor * PowerOfTwo(exponent);
    }

    /// <summary>2 raised to a whole <paramref name="exponent"/> between -1022 and 1023.</summary>
    private static double PowerOfTwo(int exponent) =>
        BitConverter.Int64BitsToDouble((long)(exponent + 1023) << 52);
}
