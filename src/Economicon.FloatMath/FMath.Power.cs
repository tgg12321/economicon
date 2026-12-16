// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.FloatMath;

public static partial class FMath
{
    /// <summary>2/3 as the sum of two doubles, the leading coefficient of the logarithm's series.</summary>
    private const double TwoThirdsHigh = 0.6666666666666666;

    private const double TwoThirdsLow = 3.700743415417188E-17;

    /// <summary>1/6 as the sum of two doubles, the cubic coefficient of the exponential's series.</summary>
    private const double SixthHigh = 0.16666666666666666;

    private const double SixthLow = 9.25185853854297E-18;

    /// <summary>The mantissa bits a double stores, the leading one it does not, and its exponent field.</summary>
    private const int StoredBits = 52;

    private const long LeadingBit = 1L << StoredBits;

    private const int ExponentField = 0x7FF;

    private const int ExponentBias = 1023;

    /// <summary>
    /// <paramref name="x"/> raised to <paramref name="y"/>, following C Annex F.10.4.4 at the special values.
    /// </summary>
    public static double Pow(double x, double y)
    {
        // Any base to no power is one, and one to any power is one, including when the other is a NaN.
        if (y == 0.0 || x == 1.0)
        {
            return 1.0;
        }

        if (double.IsNaN(x) || double.IsNaN(y))
        {
            return NotANumber;
        }

        if (double.IsInfinity(y))
        {
            return PowerOfAnInfiniteExponent(x, y);
        }

        if (x > 0.0 && !double.IsPositiveInfinity(x))
        {
            return PositivePower(x, y);
        }

        return PowerOfASpecialBase(x, y);
    }

    /// <summary>
    /// A base away from one raised to an infinite <paramref name="y"/>: the magnitude decides, so a base
    /// inside one and an exponent towards infinity meet at zero and the other two corners at infinity.
    /// </summary>
    private static double PowerOfAnInfiniteExponent(double x, double y)
    {
        var magnitude = x < 0.0 ? -x : x;
        if (magnitude == 1.0)
        {
            // Minus one is the one base whose powers neither grow nor shrink, so the standard gives it one.
            return 1.0;
        }

        return (magnitude > 1.0) == double.IsPositiveInfinity(y) ? double.PositiveInfinity : 0.0;
    }

    /// <summary>
    /// A zero, infinite or negative <paramref name="x"/> raised to a finite <paramref name="y"/> away from
    /// zero. A zero or infinite base gives a zero or an infinity, negative only where an odd whole exponent
    /// carries the sign through; a negative base has no power between the whole ones.
    /// </summary>
    private static double PowerOfASpecialBase(double x, double y)
    {
        if (x == 0.0 || double.IsInfinity(x))
        {
            var negative = double.IsNegative(x) && IsOddWholeNumber(y);
            var infinite = (x == 0.0) == (y < 0.0);
            if (infinite)
            {
                return negative ? double.NegativeInfinity : double.PositiveInfinity;
            }

            return negative ? -0.0 : 0.0;
        }

        if (!IsWholeNumber(y))
        {
            return NotANumber;
        }

        var magnitude = PositivePower(-x, y);
        return IsOddWholeNumber(y) ? -magnitude : magnitude;
    }

    /// <summary>
    /// A finite <paramref name="x"/> above zero raised to a finite <paramref name="y"/> away from zero, as
    /// e^(y ln x). The logarithm and the product are carried as a pair of doubles, because the exponential
    /// multiplies any error in its argument by the size of that argument: at the ends of the range, where
    /// y ln x reaches 710, an argument good only to a double's 2^-53 would cost the result ten bits.
    /// </summary>
    private static double PositivePower(double x, double y)
    {
        if (x == 1.0)
        {
            // The logarithm is zero here, so there is nothing for the exponent to scale.
            return 1.0;
        }

        var (logarithmHigh, logarithmLow) = WideNaturalLog(x);
        var reach = y * logarithmHigh;
        if (reach > 710.0)
        {
            return double.PositiveInfinity;
        }

        if (reach < -746.0)
        {
            return 0.0;
        }

        // Past the guards |y| is under 2^63, since |ln x| is at least 2^-53 for a base away from one, so the
        // exact product below cannot overflow while splitting its arguments.
        var (product, lost) = ExactProduct(y, logarithmHigh);
        var rest = lost + (y * logarithmLow);
        var high = product + rest;
        return WideExponential(high, rest - (high - product));
    }

    /// <summary>
    /// The natural logarithm of <paramref name="x"/>, which must be above zero and finite, as a pair of
    /// doubles good to about 2^-65 of the value. Same reduction and series as
    /// <see cref="NaturalLogParts"/>, but every step after the reduction is carried as a pair, and the
    /// series' leading coefficient 2/3 is carried as a pair too, which is what takes the pair from the 2^-57
    /// a single rounding of the correction allows to the 2^-64 the exponential needs.
    /// </summary>
    private static (double High, double Low) WideNaturalLog(double x)
    {
        var (mantissa, doublings) = MantissaAndDoublings(x);
        var fraction = mantissa - 1.0;
        var (ratioHigh, ratioLow) = ArtanhRatio(fraction);
        var (squareHigh, squareLow) = WideProduct(ratioHigh, ratioLow, ratioHigh, ratioLow);
        var (cubeHigh, cubeLow) = WideProduct(ratioHigh, ratioLow, squareHigh, squareLow);
        // ln(1 + f) = 2 artanh(s) = 2s + s³(2/3 + s²(2/5 + ...)), with s = f/(2 + f) under 0.1716.
        var pastTheSecondTerm = squareHigh * Polynomial(LogarithmSeries, 1, squareHigh);
        var (seriesHigh, seriesLow) = WideSum(TwoThirdsHigh, TwoThirdsLow, pastTheSecondTerm, 0.0);
        var (termHigh, termLow) = WideProduct(cubeHigh, cubeLow, seriesHigh, seriesLow);
        var (mantissaHigh, mantissaLow) = WideSum(2.0 * ratioHigh, 2.0 * ratioLow, termHigh, termLow);

        // k ln 2 + ln m, where k times the high part of ln 2 is exact (11 bits by 32) and the low part is
        // small enough to belong with what the sum left over.
        var whole = (double)doublings;
        var (sum, sumLost) = ExactSum(whole * Ln2High, mantissaHigh);
        var low = (sumLost + mantissaLow) + (whole * Ln2Low);
        var high = sum + low;
        return (high, low - (high - sum));
    }

    /// <summary>
    /// f / (2 + f) as a pair of doubles, where f is <paramref name="fraction"/>, between -0.2929 and 0.4143.
    /// One division gives the high part and a second divides what the first left over, which is the error of
    /// the first to within a rounding of the pair's own precision.
    /// </summary>
    private static (double High, double Low) ArtanhRatio(double fraction)
    {
        var (divisorHigh, divisorLow) = ExactSum(2.0, fraction);
        var high = fraction / divisorHigh;
        var (product, lost) = ExactProduct(high, divisorHigh);
        var residual = ((fraction - product) - lost) - (high * divisorLow);
        return (high, residual / divisorHigh);
    }

    /// <summary>
    /// e raised to the pair <paramref name="high"/> plus <paramref name="low"/>, between -746 and 710. The
    /// argument loses its whole doublings of e and the series below takes the remainder, under half of ln 2;
    /// the series' cubic coefficient 1/6 is carried as a pair, which keeps its rounding under 2^-63 of the
    /// result where a plain double would leave a fifth of a last place.
    /// </summary>
    private static double WideExponential(double high, double low)
    {
        var doublings = (int)((high * OneOverLn2) + (high >= 0.0 ? 0.5 : -0.5));
        var whole = (double)doublings;
        var (reducedHigh, reducedLost) = ExactSum(high - (whole * Ln2High), -(whole * Ln2Low));
        var rest = reducedLost + low;
        var remainderHigh = reducedHigh + rest;
        var remainderLow = rest - (remainderHigh - reducedHigh);

        // e^r - 1 = r + r²(1/2 + r(1/6 + r(1/24 + ...))), the form that keeps the result's size in r itself.
        var (squareHigh, squareLow) = WideProduct(remainderHigh, remainderLow, remainderHigh, remainderLow);
        var pastTheCubicTerm = remainderHigh * Polynomial(ExponentialSeries, 2, remainderHigh);
        var (cubicHigh, cubicLow) = WideSum(SixthHigh, SixthLow, pastTheCubicTerm, 0.0);
        var (termHigh, termLow) = WideProduct(remainderHigh, remainderLow, cubicHigh, cubicLow);
        var (seriesHigh, seriesLow) = WideSum(0.5, 0.0, termHigh, termLow);
        var (growthHigh, growthLow) = WideProduct(squareHigh, squareLow, seriesHigh, seriesLow);
        var (sumHigh, sumLow) = WideSum(remainderHigh, remainderLow, growthHigh, growthLow);
        var (factorHigh, factorLow) = WideSum(1.0, 0.0, sumHigh, sumLow);
        return ScaleByPowerOfTwo(factorHigh + factorLow, doublings);
    }

    /// <summary>The sum of two pairs of doubles, as a pair.</summary>
    private static (double High, double Low) WideSum(
        double leftHigh,
        double leftLow,
        double rightHigh,
        double rightLow)
    {
        var (sum, lost) = ExactSum(leftHigh, rightHigh);
        var rest = lost + (leftLow + rightLow);
        var high = sum + rest;
        return (high, rest - (high - sum));
    }

    /// <summary>
    /// The product of two pairs of doubles, as a pair. The product of the two low parts is left out: it is
    /// under 2^-106 of the result, past what the pair carries.
    /// </summary>
    private static (double High, double Low) WideProduct(
        double leftHigh,
        double leftLow,
        double rightHigh,
        double rightLow)
    {
        var (product, lost) = ExactProduct(leftHigh, rightHigh);
        var rest = lost + ((leftHigh * rightLow) + (leftLow * rightHigh));
        var high = product + rest;
        return (high, rest - (high - product));
    }

    /// <summary>
    /// The quotient of two pairs of doubles, as a pair: the quotient of the leading parts, corrected by what
    /// multiplying it back by the divisor leaves over.
    /// </summary>
    private static (double High, double Low) WideQuotient(
        double overHigh, double overLow, double underHigh, double underLow)
    {
        var quotient = overHigh / underHigh;
        var (product, lost) = ExactProduct(quotient, underHigh);
        var rest = (((overHigh - product) - lost) + overLow) - (quotient * underLow);

        return ExactSum(quotient, rest / underHigh);
    }

    /// <summary>Whether <paramref name="value"/> is a whole number, read from its bits.</summary>
    private static bool IsWholeNumber(double value)
    {
        var places = PlacesBelowThePoint(value);
        if (places <= 0)
        {
            // Every bit the value stores is worth one or more, so there is nothing below the point.
            return true;
        }

        if (places > StoredBits)
        {
            // The value itself is under one, which includes every subnormal.
            return false;
        }

        return (SignificandOf(value) & ((1L << places) - 1L)) == 0L;
    }

    /// <summary>
    /// Whether <paramref name="value"/> is a whole number whose last bit is set, the exponents whose power
    /// keeps the sign of a negative base. From 2^53 up every whole number is even.
    /// </summary>
    private static bool IsOddWholeNumber(double value)
    {
        var places = PlacesBelowThePoint(value);
        return places >= 0 && IsWholeNumber(value) && ((SignificandOf(value) >> places) & 1L) == 1L;
    }

    /// <summary>
    /// How many of the bits <paramref name="value"/> stores stand below the point: 52 at one, fewer the
    /// larger it is, and more below one.
    /// </summary>
    private static int PlacesBelowThePoint(double value)
    {
        var exponent = (int)(BitConverter.DoubleToInt64Bits(value) >> StoredBits) & ExponentField;
        return StoredBits - (exponent - ExponentBias);
    }

    /// <summary>The significand of <paramref name="value"/>, with the leading one a normal double leaves out.</summary>
    private static long SignificandOf(double value) =>
        (BitConverter.DoubleToInt64Bits(value) & MantissaBits) | LeadingBit;
}
