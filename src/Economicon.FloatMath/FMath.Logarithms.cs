// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.FloatMath;

public static partial class FMath
{
    /// <summary>1 / ln 10 as the sum of two doubles, for turning a natural logarithm into a decimal one.</summary>
    private const double OneOverLn10High = 0.4342944819032518;

    /// <summary>What <see cref="OneOverLn10High"/> leaves out, to a further 53 bits.</summary>
    private const double OneOverLn10Low = 1.098319650216765E-17;

    /// <summary>The mantissa bits of the square root of two, the middle of the interval the series uses.</summary>
    private const long SquareRootOfTwoMantissa = 0x6A09E667F3BCD;

    /// <summary>The bits of the smallest normal double, 2^-1022: below it a double has fewer than 53 bits.</summary>
    private const long SmallestNormalBits = 0x0010000000000000;

    /// <summary>The 52 mantissa bits of a double.</summary>
    private const long MantissaBits = 0x000FFFFFFFFFFFFF;

    /// <summary>
    /// 2^27 + 1. Multiplying by it and subtracting the argument back leaves the top 26 bits of a double, so a
    /// product of two halves fits exactly in one (Dekker 1971).
    /// </summary>
    private const double HalfSplitter = 134217729.0;

    /// <summary>The natural logarithm of <paramref name="x"/>.</summary>
    public static double Log(double x)
    {
        if (double.IsNaN(x) || x < 0.0)
        {
            return NotANumber;
        }

        if (x == 0.0)
        {
            return double.NegativeInfinity;
        }

        if (double.IsPositiveInfinity(x))
        {
            return x;
        }

        return NaturalLogParts(x).High;
    }

    /// <summary>
    /// The base ten logarithm of <paramref name="x"/>. The natural logarithm is computed to about 2^-62 of
    /// its value and only then divided by ln 10, so the division's rounding is the only one that shows.
    /// </summary>
    public static double Log10(double x)
    {
        if (double.IsNaN(x) || x < 0.0)
        {
            return NotANumber;
        }

        if (x == 0.0)
        {
            return double.NegativeInfinity;
        }

        if (double.IsPositiveInfinity(x))
        {
            return x;
        }

        var (high, low) = NaturalLogParts(x);
        var (product, lost) = ExactProduct(high, OneOverLn10High);
        return product + ((lost + (high * OneOverLn10Low)) + (low * OneOverLn10High));
    }

    /// <summary>
    /// The natural logarithm of <paramref name="x"/>, which must be above zero and finite, as a high part and
    /// the rest. The argument becomes 2^k times a mantissa between 1/sqrt(2) and sqrt(2); the mantissa goes
    /// through the series below, and the two are added without losing what either rounding left over, so the
    /// pair together is good to about 2^-62 of the value even where the parts cancel (arguments near one).
    /// </summary>
    private static (double High, double Low) NaturalLogParts(double x)
    {
        var (mantissaValue, doublings) = MantissaAndDoublings(x);
        var whole = (double)doublings;
        var fraction = mantissaValue - 1.0;
        var ratio = fraction / (2.0 + fraction);
        var halfSquare = 0.5 * fraction * fraction;
        // ln(1 + f) = f - f²/2 + s(f²/2 + R(s²)), the form that keeps the cancellation in the exact part f,
        // plus the low part of k ln 2, which belongs with the small terms.
        var correction = (ratio * (halfSquare + (ratio * ratio * Polynomial(LogarithmSeries, 0, ratio * ratio))))
            + (whole * Ln2Low);
        var (withoutSquare, squareLost) = ExactSum(fraction, -halfSquare);
        var (corrected, correctionLost) = ExactSum(withoutSquare, correction);
        var (sum, sumLost) = ExactSum(whole * Ln2High, corrected);
        var rest = (sumLost + correctionLost) + squareLost;
        var high = sum + rest;
        return (high, rest - (high - sum));
    }

    /// <summary>
    /// Splits <paramref name="x"/>, which must be above zero and finite, into a mantissa between 1/sqrt(2)
    /// and sqrt(2) and the number of doublings that takes it back: x = mantissa * 2^doublings, exactly.
    /// </summary>
    private static (double Mantissa, int Doublings) MantissaAndDoublings(double x)
    {
        var bits = BitConverter.DoubleToInt64Bits(x);
        var doublings = 0;
        if (bits < SmallestNormalBits)
        {
            // A subnormal carries fewer than 53 bits where it stands. Moving it up is exact, so a series in
            // the mantissa sees the same bits it would have had as a normal number.
            bits = BitConverter.DoubleToInt64Bits(x * PowerOfTwo(54));
            doublings = -54;
        }

        doublings += (int)(bits >> 52) - 1023;
        var mantissa = bits & MantissaBits;
        // Over sqrt(2) the mantissa is halved and the doubling counted instead, which keeps a series'
        // argument under 0.1716 in magnitude and the whole result's size in its first term.
        var halving = mantissa >= SquareRootOfTwoMantissa ? 1 : 0;
        return (BitConverter.Int64BitsToDouble(mantissa | ((long)(1023 - halving) << 52)), doublings + halving);
    }

    /// <summary>
    /// ln(1 + f) - 2s - s³·2/3 over s³, where s = f/(2 + f): the odd series of 2·artanh in s² from its third
    /// term, 2/(2i + 1) for i = 1 to 12. The first term left out is 2 s^27/27, under 2^-72 of the result over
    /// the mantissa interval, so the series is finer than the pair of doubles that carries it.
    /// </summary>
    /// <remarks>A field, not a span property, for the reason given on <see cref="ExponentialSeries"/>.</remarks>
    private static readonly ImmutableArray<double> LogarithmSeries =
    [
        0.6666666666666666,
        0.4,
        0.2857142857142857,
        0.2222222222222222,
        0.18181818181818182,
        0.15384615384615385,
        0.13333333333333333,
        0.11764705882352941,
        0.10526315789473684,
        0.09523809523809523,
        0.08695652173913043,
        0.08,
    ];

    /// <summary>
    /// <paramref name="left"/> plus <paramref name="right"/>, as the sum a double can hold and the part the
    /// rounding lost; the two together are the exact sum, whatever the operands' sizes (Knuth, The Art of
    /// Computer Programming volume 2, theorem 4.2.2B).
    /// </summary>
    private static (double Sum, double Lost) ExactSum(double left, double right)
    {
        var sum = left + right;
        var rightPart = sum - left;
        return (sum, (left - (sum - rightPart)) + (right - rightPart));
    }

    /// <summary>
    /// <paramref name="left"/> times <paramref name="right"/>, as the product a double can hold and the part
    /// the rounding lost, from the four products of their halves (Dekker 1971). Both operands must be well
    /// inside the range for <see cref="HalfSplitter"/> to work; the logarithms are at most 745 in magnitude.
    /// </summary>
    private static (double Product, double Lost) ExactProduct(double left, double right)
    {
        var (leftHigh, leftLow) = Halves(left);
        var (rightHigh, rightLow) = Halves(right);
        var product = left * right;
        var lost = (((leftHigh * rightHigh) - product) + (leftHigh * rightLow) + (leftLow * rightHigh))
            + (leftLow * rightLow);
        return (product, lost);
    }

    /// <summary>
    /// <paramref name="value"/> as two parts of 26 bits each, which add back to it exactly and whose products
    /// with another such part are exact.
    /// </summary>
    private static (double High, double Low) Halves(double value)
    {
        var spread = value * HalfSplitter;
        var high = spread - (spread - value);
        return (high, value - high);
    }
}
