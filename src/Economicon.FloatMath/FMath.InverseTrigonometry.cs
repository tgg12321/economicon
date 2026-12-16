// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.FloatMath;

public static partial class FMath
{
    /// <summary>pi as the sum of two doubles, the half turn the second and third quadrants are measured by.</summary>
    private const double PiHigh = 3.141592653589793;

    private const double PiLow = 1.2246467991473532E-16;

    /// <summary>3pi/4, the direction of the second quadrant's diagonal, where both legs are infinite.</summary>
    private const double ThreeQuarterPi = 2.356194490192345;

    /// <summary>The smallest normal double, below which the exponent field no longer carries a value's place.</summary>
    private const double SmallestNormal = 2.2250738585072014E-308;

    /// <summary>
    /// The smallest doubling a ratio can be put back at once its two legs have been scaled apart. Below it
    /// the quotient's lower half would fall out of the normal range, and there the arc tangent of a ratio is
    /// the ratio: the two differ by a third of its cube, which is under 2^-1800 of it.
    /// </summary>
    private const int SmallestScaledRatio = -900;

    /// <summary>
    /// The lowest doubling <see cref="ScaleByPowerOfTwo"/> takes. Every ratio below it scales to a zero
    /// anyway, since the quotient being scaled is under two.
    /// </summary>
    private const int LowestScaling = -2044;

    /// <summary>
    /// The arc tangents of the nine eighths from zero to one, each as the sum of two doubles. They are the
    /// corners the arc tangent below is measured from, so a reduced fraction never exceeds a sixteenth.
    /// </summary>
    internal static readonly ImmutableArray<double> ArctangentCornerHighs =
    [
        0.0,
        0.12435499454676144,
        0.24497866312686414,
        0.35877067027057225,
        0.4636476090008061,
        0.5585993153435624,
        0.6435011087932844,
        0.7188299996216245,
        0.7853981633974483,
    ];

    internal static readonly ImmutableArray<double> ArctangentCornerLows =
    [
        0.0,
        -3.1253241424539383E-18,
        1.0698755618734451E-17,
        -2.4623815582638635E-17,
        2.2698777452961687E-17,
        -5.4556305485916264E-18,
        1.5834785051444286E-17,
        -2.1478388444456983E-17,
        3.061616997868383E-17,
    ];

    /// <summary>
    /// What multiplies u^3 in the arc tangent of u: the odd reciprocals with alternating signs. A reduced
    /// fraction is at most a sixteenth, so the first term left out is under 2^-72 of the answer.
    /// </summary>
    private static readonly ImmutableArray<double> ArctangentTerms =
    [
        -0.3333333333333333,
        0.2,
        -0.14285714285714285,
        0.1111111111111111,
        -0.09090909090909091,
        0.07692307692307693,
        -0.06666666666666667,
        0.058823529411764705,
        -0.05263157894736842,
    ];

    /// <summary>
    /// The angle in radians whose sine is <paramref name="x"/>, from -pi/2 to pi/2, or not a number where
    /// <paramref name="x"/> is outside the range a sine covers.
    /// </summary>
    public static double Asin(double x)
    {
        if (double.IsNaN(x) || x > 1.0 || x < -1.0)
        {
            return NotANumber;
        }

        if (x > -TinyAngle && x < TinyAngle)
        {
            // asin x differs from x by x^3/6, under 2^-55 of x, and returning the argument keeps a zero's sign.
            return x;
        }

        var magnitude = x < 0.0 ? -x : x;
        if (magnitude == 1.0)
        {
            return x < 0.0 ? -HalfPiHigh : HalfPiHigh;
        }

        // The sine is the far leg over the hypotenuse, so the angle is the arc tangent of that leg over the
        // one beside it. The near leg is carried as a pair: at a half its own rounding alone would already
        // cost most of a last place of the angle.
        var (legHigh, legLow) = AdjacentLeg(magnitude);
        var angle = ArctangentOfRatio(magnitude, 0.0, legHigh, legLow).High;

        return x < 0.0 ? -angle : angle;
    }

    /// <summary>
    /// The angle in radians whose cosine is <paramref name="x"/>, from 0 to pi, or not a number where
    /// <paramref name="x"/> is outside the range a cosine covers.
    /// </summary>
    public static double Acos(double x)
    {
        if (double.IsNaN(x) || x > 1.0 || x < -1.0)
        {
            return NotANumber;
        }

        if (x == 1.0)
        {
            return 0.0;
        }

        if (x == -1.0)
        {
            return PiHigh;
        }

        // The arc cosine of the magnitude is the arc tangent of the near leg over the far one, which is the
        // arc sine's ratio turned over; a negative argument reflects that angle through a quarter turn.
        var magnitude = x < 0.0 ? -x : x;
        var (legHigh, legLow) = AdjacentLeg(magnitude);
        var (cornerHigh, cornerLow) = ArctangentOfRatio(legHigh, legLow, magnitude, 0.0);

        return x < 0.0 ? WideSum(PiHigh, PiLow, -cornerHigh, -cornerLow).High : cornerHigh;
    }

    /// <summary>
    /// The direction in radians of the vector <paramref name="y"/> up and <paramref name="x"/> across, from
    /// -pi to pi. The quadrant comes from the two signs, which is why the answer covers the whole turn where
    /// the arc tangent of the ratio alone covers half of it: a negative breadth adds a half turn, and a
    /// negative height, a signed zero included, takes the mirror image of the upper half.
    /// </summary>
    public static double Atan2(double y, double x)
    {
        if (double.IsNaN(y) || double.IsNaN(x))
        {
            return NotANumber;
        }

        if (double.IsInfinity(y) || double.IsInfinity(x))
        {
            return AtAnInfiniteLeg(y, x);
        }

        var height = y < 0.0 ? -y : y;
        var breadth = x < 0.0 ? -x : x;
        double quarter;
        if (height == 0.0 && breadth == 0.0)
        {
            // The origin points nowhere, so the standard reads the sign of the breadth alone: a vector that
            // came round the negative side of the axis is a half turn, and one from the positive side, none.
            quarter = double.IsNegative(x) ? PiHigh : 0.0;
        }
        else
        {
            var (cornerHigh, cornerLow) = ArctangentOfRatio(height, 0.0, breadth, 0.0);
            quarter = double.IsNegative(x)
                ? WideSum(PiHigh, PiLow, -cornerHigh, -cornerLow).High
                : cornerHigh;
        }

        return double.IsNegative(y) ? -quarter : quarter;
    }

    /// <summary>
    /// The direction of a vector with an infinite leg, which the standard fixes at a whole number of eighths
    /// of a turn: two infinite legs point along a diagonal, an infinite height points along the up axis, and
    /// an infinite breadth flattens the vector onto the across axis however tall it is.
    /// </summary>
    private static double AtAnInfiniteLeg(double y, double x)
    {
        if (double.IsInfinity(y) && double.IsInfinity(x))
        {
            var diagonal = double.IsPositiveInfinity(x) ? QuarterPi : ThreeQuarterPi;
            return double.IsNegative(y) ? -diagonal : diagonal;
        }

        if (double.IsInfinity(y))
        {
            return double.IsNegative(y) ? -HalfPiHigh : HalfPiHigh;
        }

        var alongTheAxis = double.IsPositiveInfinity(x) ? 0.0 : PiHigh;

        return double.IsNegative(y) ? -alongTheAxis : alongTheAxis;
    }

    /// <summary>
    /// The square root of one less the square of <paramref name="leg"/>, as a pair: the leg beside the angle
    /// in a right triangle whose far leg is <paramref name="leg"/> and whose hypotenuse is one. The square
    /// root the hardware gives is correct to a last place, and one step of Newton's method on the exact
    /// remainder carries it to twice that. <paramref name="leg"/> must be under one, or the root is zero and
    /// the step divides by it.
    /// </summary>
    private static (double High, double Low) AdjacentLeg(double leg)
    {
        var (square, squareLost) = ExactProduct(leg, leg);
        var (restHigh, restLow) = WideSum(1.0, 0.0, -square, -squareLost);
        var root = double.Sqrt(restHigh);
        var (rootSquare, rootLost) = ExactProduct(root, root);
        var correction = (((restHigh - rootSquare) - rootLost) + restLow) / (root + root);

        return ExactSum(root, correction);
    }

    /// <summary>
    /// The arc tangent of one pair of doubles over another, both of them positive or zero, as a pair from 0
    /// to pi/2. A ratio above one is turned over and its angle taken off a quarter turn, so the fraction the
    /// series below sees is never more than one.
    /// </summary>
    private static (double High, double Low) ArctangentOfRatio(
        double overHigh, double overLow, double underHigh, double underLow)
    {
        var inverted = overHigh > underHigh;
        var topHigh = inverted ? underHigh : overHigh;
        var topLow = inverted ? underLow : overLow;
        var bottomHigh = inverted ? overHigh : underHigh;
        var bottomLow = inverted ? overLow : underLow;

        // Each leg is scaled into a doubling of one before the two are divided. The exact product the
        // division leans on splits its operands in half, which overflows above 2^996 and drops the lower
        // half below the normal range, and one scaling cannot bring both legs in when they are worlds
        // apart; so each gets its own, and the difference goes back on the quotient afterwards.
        var topPlace = PlaceOf(topHigh);
        var bottomPlace = PlaceOf(bottomHigh);
        var (ratioHigh, ratioLow) = WideQuotient(
            ScaledExactly(topHigh, -topPlace),
            ScaledExactly(topLow, -topPlace),
            ScaledExactly(bottomHigh, -bottomPlace),
            ScaledExactly(bottomLow, -bottomPlace));
        var place = topPlace - bottomPlace;

        var (cornerHigh, cornerLow) = place < SmallestScaledRatio
            ? (ScaleByPowerOfTwo(ratioHigh, place < LowestScaling ? LowestScaling : place), 0.0)
            : ArctangentOfAFraction(ScaledExactly(ratioHigh, place), ScaledExactly(ratioLow, place));

        return inverted
            ? WideSum(HalfPiHigh, HalfPiLow, -cornerHigh, -cornerLow)
            : (cornerHigh, cornerLow);
    }

    /// <summary>
    /// The arc tangent of a fraction from zero to one, given as a pair, as a pair. The fraction is taken to
    /// the nearest eighth and only the difference goes through the series: arc tangent t less arc tangent c
    /// is the arc tangent of (t - c) / (1 + t c) whatever c is, so the eighth cannot make the answer wrong,
    /// and both ends of that fraction are exact. The eighth has three bits, and t less c is exact because
    /// the eighth is within half of t.
    /// </summary>
    private static (double High, double Low) ArctangentOfAFraction(double high, double low)
    {
        if (high < TinyAngle)
        {
            // arc tangent t differs from t by a third of its cube, under 2^-54 of t, so the pair is already
            // the answer to everything a double can hold.
            return (high, low);
        }

        var eighth = (int)((high * 8.0) + 0.5);
        var corner = eighth * 0.125;
        var (denominatorHigh, denominatorLow) = WideProduct(corner, 0.0, high, low);
        (denominatorHigh, denominatorLow) = WideSum(1.0, 0.0, denominatorHigh, denominatorLow);
        var (reducedHigh, reducedLow) =
            WideQuotient(high - corner, low, denominatorHigh, denominatorLow);
        var (seriesHigh, seriesLow) = ArctangentSeries(reducedHigh, reducedLow);

        return WideSum(
            ArctangentCornerHighs[eighth], ArctangentCornerLows[eighth], seriesHigh, seriesLow);
    }

    /// <summary>
    /// The arc tangent of a fraction at most a sixteenth, given as a pair, as a pair. The series runs on the
    /// leading part and the trailing part is carried through the slope, which is one less the square.
    /// </summary>
    private static (double High, double Low) ArctangentSeries(double high, double low)
    {
        var square = high * high;
        var tail = (high * square * Polynomial(ArctangentTerms, 0, square)) + (low - (low * square));

        return ExactSum(high, tail);
    }

    /// <summary>
    /// Which doubling <paramref name="value"/> sits in: the exponent of the largest power of two at or below
    /// its magnitude, and -2045 for a zero. A subnormal is read after a scaling that makes it normal, since
    /// the exponent field alone does not carry a subnormal's place.
    /// </summary>
    private static int PlaceOf(double value)
    {
        var magnitude = value < 0.0 ? -value : value;

        return magnitude >= SmallestNormal
            ? StoredBits - PlacesBelowThePoint(value)
            : StoredBits - PlacesBelowThePoint(value * PowerOfTwo(1022)) - 1022;
    }

    /// <summary>
    /// <paramref name="value"/> times 2^<paramref name="doublings"/>, exactly, for a result the range still
    /// holds. <see cref="ScaleByPowerOfTwo"/> rounds once instead, which is what a subnormal result needs;
    /// this one splits the scaling in two halves so that no step overflows on the way to a result that fits.
    /// </summary>
    private static double ScaledExactly(double value, int doublings) =>
        value * PowerOfTwo(doublings / 2) * PowerOfTwo(doublings - (doublings / 2));
}
