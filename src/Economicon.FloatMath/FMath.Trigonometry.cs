// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.FloatMath;

public static partial class FMath
{
    /// <summary>pi/2 as the sum of two doubles, what a reduced fraction of a quarter turn is scaled by.</summary>
    private const double HalfPiHigh = 1.5707963267948966;

    private const double HalfPiLow = 6.123233995736766E-17;

    /// <summary>pi/4, the largest angle the series below take directly.</summary>
    private const double QuarterPi = 0.7853981633974483;

    /// <summary>
    /// 2^-27. Below this, sin x and tan x round to x: both differ from x by x^3/6, which is under 2^-56 of x,
    /// well inside half a last place. Returning the argument is also what keeps the sign of a zero.
    /// </summary>
    private const double TinyAngle = 7.450580596923828E-09;

    /// <summary>The sine of an angle in radians.</summary>
    public static double Sin(double x)
    {
        if (double.IsNaN(x) || double.IsInfinity(x))
        {
            return NotANumber;
        }

        if (x > -TinyAngle && x < TinyAngle)
        {
            return x;
        }

        var (quadrant, high, low) = QuarterTurns(x < 0.0 ? -x : x);
        var sine = SineOfTheQuadrant(quadrant, high, low);

        return x < 0.0 ? -sine : sine;
    }

    /// <summary>The cosine of an angle in radians.</summary>
    public static double Cos(double x)
    {
        if (double.IsNaN(x) || double.IsInfinity(x))
        {
            return NotANumber;
        }

        var (quadrant, high, low) = QuarterTurns(x < 0.0 ? -x : x);

        return CosineOfTheQuadrant(quadrant, high, low);
    }

    /// <summary>
    /// The tangent of an angle in radians, as the quotient of the sine and the cosine of the reduced angle,
    /// both carried to twice a double's precision so the quotient keeps every bit it needs. An angle whose
    /// reduced remainder is tiny, which is as close to a pole as a double comes, gives a large finite
    /// tangent, never an infinity: the nearest double to a multiple of pi/2 is still 2^-61 of a turn away.
    /// </summary>
    public static double Tan(double x)
    {
        if (double.IsNaN(x) || double.IsInfinity(x))
        {
            return NotANumber;
        }

        if (x > -TinyAngle && x < TinyAngle)
        {
            return x;
        }

        var (quadrant, high, low) = QuarterTurns(x < 0.0 ? -x : x);
        var (sineHigh, sineLow) = SineParts(high, low);
        var (cosineHigh, cosineLow) = CosineParts(high, low);
        var tangent = (quadrant & 1) == 0
            ? Quotient(sineHigh, sineLow, cosineHigh, cosineLow)
            : -Quotient(cosineHigh, cosineLow, sineHigh, sineLow);

        return x < 0.0 ? -tangent : tangent;
    }

    /// <summary>
    /// The sine and the cosine of one angle, reduced once. Each is the bits <see cref="Sin"/> and
    /// <see cref="Cos"/> return for the same angle: the three go through the same reduction and the same
    /// series.
    /// </summary>
    public static (double Sine, double Cosine) SinCos(double x)
    {
        if (double.IsNaN(x) || double.IsInfinity(x))
        {
            return (NotANumber, NotANumber);
        }

        if (x > -TinyAngle && x < TinyAngle)
        {
            return (x, 1.0);
        }

        var (quadrant, high, low) = QuarterTurns(x < 0.0 ? -x : x);
        var sine = SineOfTheQuadrant(quadrant, high, low);

        return (x < 0.0 ? -sine : sine, CosineOfTheQuadrant(quadrant, high, low));
    }

    /// <summary>
    /// The sine of a reduced angle standing <paramref name="quadrant"/> quarter turns on, from the series for
    /// whichever of the two the quadrant asks for.
    /// </summary>
    private static double SineOfTheQuadrant(int quadrant, double high, double low)
    {
        var (sine, _) = (quadrant & 1) == 0 ? SineParts(high, low) : CosineParts(high, low);

        return quadrant < 2 ? sine : -sine;
    }

    /// <summary>The cosine of a reduced angle standing <paramref name="quadrant"/> quarter turns on.</summary>
    private static double CosineOfTheQuadrant(int quadrant, double high, double low)
    {
        var (cosine, _) = (quadrant & 1) == 0 ? CosineParts(high, low) : SineParts(high, low);

        return quadrant == 1 || quadrant == 2 ? -cosine : cosine;
    }

    /// <summary>
    /// How many quarter turns stand in <paramref name="magnitude"/> and what is left over, as a pair of
    /// doubles. The remainder is at most pi/4 away from the quarter turn, so it may be negative: an angle
    /// just past a quarter turn counts that turn and leaves a small negative remainder.
    /// </summary>
    /// <remarks>
    /// Payne and Hanek's reduction. Multiplying the angle by 2/pi in a double throws away the bits that
    /// decide the answer: at 10^20 radians the quarter turn count takes 67 bits, so a double's 53 leave
    /// nothing. Instead the angle's significand is multiplied by a window of the bits of 2/pi chosen by its
    /// exponent: the bits above the window contribute whole multiples of four quarter turns, which the sine
    /// and the cosine cannot tell from none, and the bits below it are too small to reach a double's last
    /// place.
    /// </remarks>
    private static (int Quadrant, double High, double Low) QuarterTurns(double magnitude)
    {
        if (magnitude <= QuarterPi)
        {
            return (0, magnitude, 0.0);
        }

        // The window starts one bit above the angle's leading bit, where bit j of 2/pi sits at table bit
        // j + 127: the two leading zero limbs stand in for the bits above the point the angle never reaches.
        var firstBitNeeded = 126 - PlacesBelowThePoint(magnitude);
        var limb = firstBitNeeded >> 6;
        var offset = firstBitNeeded & 63;
        var significand = (ulong)SignificandOf(magnitude);

        var low = (UInt128)significand * Window(limb + 2, offset);
        var middle = ((UInt128)significand * Window(limb + 1, offset)) + (ulong)(low >> 64);
        var top = ((UInt128)significand * Window(limb, offset)) + (ulong)(middle >> 64);

        // The product's two leading bits are the quarter turns; what follows them is the fraction of one,
        // shifted up into the top of the three limbs. Anything above the pair is a multiple of four turns.
        var quadrant = (int)((ulong)(top >> 62) & 3UL);
        var leading = ((ulong)top << 2) | ((ulong)(middle >> 62) & 3UL);
        var second = ((ulong)middle << 2) | ((ulong)(low >> 62) & 3UL);
        var third = (ulong)low << 2;

        if ((leading >> 63) != 0UL)
        {
            // Past half a quarter turn: count the next turn and leave a negative remainder, so that the
            // series always see an angle of at most pi/4.
            quadrant = (quadrant + 1) & 3;
            (leading, second, third) = Negated(leading, second, third);
            var (negatedHigh, negatedLow) = ScaledByHalfPi(leading, second, third);

            return (quadrant, -negatedHigh, -negatedLow);
        }

        var (remainderHigh, remainderLow) = ScaledByHalfPi(leading, second, third);

        return (quadrant, remainderHigh, remainderLow);
    }

    /// <summary>
    /// The fraction of a quarter turn the three limbs hold, times pi/2, as a pair of doubles. The fraction's
    /// leading bit can stand anywhere in the first limb, so the three pieces are summed as a pair rather than
    /// shifted up first; the bits past the third limb are under 2^-192 of a turn, far below the 2^-136 the
    /// table's own width already costs.
    /// </summary>
    private static (double High, double Low) ScaledByHalfPi(ulong leading, ulong second, ulong third)
    {
        var firstBits = leading >> 11;
        var nextBits = ((leading & 0x7FFUL) << 42) | (second >> 22);
        var lastBits = ((second & 0x3FFFFFUL) << 31) | (third >> 33);
        var first = firstBits * PowerOfTwo(-53);
        var next = nextBits * PowerOfTwo(-106);
        var last = lastBits * PowerOfTwo(-159);
        var (fractionHigh, fractionLow) = WideSum(first, 0.0, next, last);

        return WideProduct(fractionHigh, fractionLow, HalfPiHigh, HalfPiLow);
    }

    /// <summary>What the three limbs hold subtracted from one, in two's complement, which is exact.</summary>
    private static (ulong Leading, ulong Second, ulong Third) Negated(ulong leading, ulong second, ulong third)
    {
        var carried = ~third + 1UL;
        var middle = ~second + (carried == 0UL ? 1UL : 0UL);
        var top = ~leading + (carried == 0UL && middle == 0UL ? 1UL : 0UL);

        return (top, middle, carried);
    }

    /// <summary>
    /// The 64 bits of 2/pi starting <paramref name="offset"/> bits into <paramref name="limb"/> of the table.
    /// </summary>
    private static ulong Window(int limb, int offset) =>
        offset == 0
            ? TwoOverPiBits[limb]
            : (TwoOverPiBits[limb] << offset) | (TwoOverPiBits[limb + 1] >> (64 - offset));

    /// <summary>sin of an angle at most pi/4, given as a pair of doubles, as a pair.</summary>
    private static (double High, double Low) SineParts(double high, double low)
    {
        var square = high * high;
        var tail = (high * square * Polynomial(SineSeries, 0, square)) + (low - (low * square * 0.5));

        return ExactSum(high, tail);
    }

    /// <summary>
    /// cos of an angle at most pi/4, given as a pair of doubles, as a pair. One minus half the square loses
    /// the bits the subtraction cancels, so what it cancelled is added back before the series.
    /// </summary>
    private static (double High, double Low) CosineParts(double high, double low)
    {
        var square = high * high;
        var half = 0.5 * square;
        var leading = 1.0 - half;
        var tail = ((1.0 - leading) - half)
            + ((square * square * Polynomial(CosineSeries, 0, square)) - (high * low));

        return ExactSum(leading, tail);
    }

    /// <summary>
    /// The quotient of two pairs of doubles, rounded once: the quotient of the leading parts, corrected by
    /// what multiplying it back by the divisor leaves over.
    /// </summary>
    private static double Quotient(double overHigh, double overLow, double underHigh, double underLow)
    {
        var quotient = overHigh / underHigh;
        var (product, lost) = ExactProduct(quotient, underHigh);
        var rest = (((overHigh - product) - lost) + overLow) - (quotient * underLow);

        return quotient + (rest / underHigh);
    }

    /// <summary>
    /// The bits of 2/pi, from the first below the point, after two zero limbs: the angle's exponent chooses a
    /// 192-bit window of them, which for the largest double reaches bit 1161. Derived in this session by
    /// Machin's formula and checked against the reference's own pi, bit for bit
    /// (work/m2-decimal-math/progress.md, T5; <c>ReductionTests</c>).
    /// </summary>
    internal static readonly ImmutableArray<ulong> TwoOverPiBits =
    [
        0x0000000000000000,
        0x0000000000000000,
        0xA2F9836E4E441529,
        0xFC2757D1F534DDC0,
        0xDB6295993C439041,
        0xFE5163ABDEBBC561,
        0xB7246E3A424DD2E0,
        0x06492EEA09D1921C,
        0xFE1DEB1CB129A73E,
        0xE88235F52EBB4484,
        0xE99C7026B45F7E41,
        0x3991D639835339F4,
        0x9C845F8BBDF9283B,
        0x1FF897FFDE05980F,
        0xEF2F118B5A0A6D1F,
        0x6D367ECF27CB09B7,
        0x4F463F669E5FEA2D,
        0x7527BAC7EBE5F17B,
        0x3D0739F78A5292EA,
        0x6BFB5FB11F8D5D08,
        0x56033046FC7B6BAB,
    ];

    /// <summary>
    /// sin r / r^3 as a series in r^2: the Taylor coefficients 1/(2k+3)! with alternating signs, to r^17,
    /// whose own truncation is under 2^-63 of the result for every angle up to pi/4.
    /// </summary>
    private static readonly ImmutableArray<double> SineSeries =
    [
        -0.16666666666666666,
        0.008333333333333333,
        -0.0001984126984126984,
        2.7557319223985893E-06,
        -2.505210838544172E-08,
        1.6059043836821613E-10,
        -7.647163731819816E-13,
        2.8114572543455206E-15,
    ];

    /// <summary>
    /// (cos r - 1 + r^2/2) / r^4 as a series in r^2: the Taylor coefficients 1/(2k+4)! with alternating
    /// signs, to r^18, truncating under 2^-68 of the result.
    /// </summary>
    private static readonly ImmutableArray<double> CosineSeries =
    [
        0.041666666666666664,
        -0.001388888888888889,
        2.48015873015873E-05,
        -2.755731922398589E-07,
        2.08767569878681E-09,
        -1.1470745597729725E-11,
        4.779477332387385E-14,
        -1.5619206968586225E-16,
    ];
}
