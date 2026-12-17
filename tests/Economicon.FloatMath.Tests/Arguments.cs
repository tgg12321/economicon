// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The arguments the accuracy and fingerprint tests put through the library. A counter becomes a double by
/// mixing its bits and shaping them, so one run covers the ordinary range and every edge with its own path
/// through the code - the ends of what a double holds, subnormal arguments and results, and the arguments
/// near one where a logarithm's parts cancel - and covers them in the same order on every machine. Built
/// from bit patterns and arithmetic alone, so none of the runtime's own mathematics reaches an argument.
/// </summary>
internal static class Arguments
{
    /// <summary>
    /// Arguments of the exponential worth naming: the ends of the finite results, the edges either side of
    /// the smallest result above zero, zero and one, and the largest argument whose result is subnormal.
    /// </summary>
    private static readonly double[] ExponentialEdges =
    [
        0.0,
        -0.0,
        1.0,
        -1.0,
        709.782712893384,
        709.78271289338397,
        -745.1332191019411,
        -745.13321910194,
        -708.3964185322641,
        -708.39641853226408,
        0.6931471805599453,
        -0.6931471805599453,
        5e-324,
        -5e-324,
        1e-300,
        -1e-300,
    ];

    /// <summary>
    /// Arguments of the logarithms worth naming: one, the ends of what a double holds, the two sides of the
    /// square root of two where the mantissa reduction changes which way it goes, and the powers of ten whose
    /// base ten logarithm is a whole number.
    /// </summary>
    private static readonly double[] LogarithmEdges =
    [
        1.0,
        0.9999999999999999,
        1.0000000000000002,
        5e-324,
        1e-323,
        2.2250738585072014e-308,
        2.225073858507201e-308,
        1.7976931348623157e308,
        1.4142135623730951,
        1.414213562373095,
        0.7071067811865476,
        0.7071067811865475,
        10.0,
        1e22,
        1e-15,
        0.5,
    ];

    /// <summary>
    /// Pairs the power is worth naming: whole powers that come out exact, the cube of a negative base and
    /// the square that cancels its sign, a base one last place either side of one against an exponent large
    /// enough to be felt, an exponent too large for its parity to be read, the ends of what a double holds,
    /// the smallest result above zero and the first pair either side of it, and a root.
    /// </summary>
    private static readonly (double Base, double Exponent)[] PowerEdges =
    [
        (2.0, 3.0),
        (-2.0, 3.0),
        (-2.0, 2.0),
        (10.0, 22.0),
        (1.0000000000000002, 1e16),
        (0.9999999999999999, 1e16),
        (-1.0, 1e300),
        (-0.5, 1001.0),
        (1.7976931348623157e308, 1.0),
        (2.2250738585072014e-308, 0.5),
        (5e-324, 1.0),
        (2.0, -1074.0),
        (2.0, -1075.0),
        (2.0, 1024.0),
        (0.5, 1074.0),
        (3.0, 0.5),
    ];

    /// <summary>
    /// Angles worth naming: the signed zeros, the double nearest a quarter turn and its neighbours, the
    /// halves and whole turns either side of them, the smallest angle above zero, the largest finite angle,
    /// and the argument Kahan's worst case names, whose reduced angle is the smallest any double has.
    /// </summary>
    private static readonly double[] TrigonometryEdges =
    [
        0.0,
        -0.0,
        1.5707963267948966,
        1.5707963267948968,
        1.5707963267948963,
        0.7853981633974483,
        3.141592653589793,
        4.71238898038469,
        6.283185307179586,
        5e-324,
        1e-300,
        1.7976931348623157e308,
        5.319372648326541e255,
        -5.319372648326541e255,
        1e22,
        -1e22,
    ];

    /// <summary>
    /// The doubles closest to a multiple of a quarter turn at ten sizes across the range, found by taking the
    /// best rational approximation of two over pi scaled by each size (the convergents of its continued
    /// fraction). Each lands within two to the minus 53 of a multiple of a quarter turn as a fraction of the
    /// turn, which is as near as a double of that size gets, so reducing one leaves almost nothing behind.
    /// </summary>
    private static readonly double[] NearQuarterTurns =
    [
        5848238277.541742,
        6134899525417045.0,
        1.2094912707964283e+23,
        7.152299459388533e+39,
        4.770784740438838e+75,
        1.2890478281807222e+136,
        7.239880809428765e+195,
        5.319372648326541e+255,
        3.580703081615749e+286,
        1.241672507613542e+308,
    ];

    /// <summary>
    /// Arguments of the arc sine and arc cosine worth naming: the signed zeros, the ends of the domain and
    /// the doubles just inside them, the halves, the sine of an eighth and of a third of a turn, the
    /// argument one last place below a half, the smallest argument above zero, and a tenth.
    /// </summary>
    private static readonly double[] UnitRangeEdges =
    [
        0.0,
        -0.0,
        1.0,
        -1.0,
        0.9999999999999999,
        -0.9999999999999999,
        0.9999999999999998,
        0.5,
        -0.5,
        0.49999999999999994,
        0.7071067811865476,
        0.8660254037844386,
        5e-324,
        -5e-324,
        1e-300,
        0.1,
    ];

    /// <summary>
    /// Directions worth naming: the four axes, where the sign of a zero is all that says which way round the
    /// half turn the vector came; the four diagonals; the two ends of the range against each other, whose
    /// ratio overflows one way and underflows the other; the largest finite leg against itself; and a leg
    /// one last place off a diagonal, where the answer sits either side of an eighth of a turn.
    /// </summary>
    private static readonly (double Y, double X)[] DirectionEdges =
    [
        (0.0, 1.0),
        (-0.0, 1.0),
        (0.0, -1.0),
        (-0.0, -1.0),
        (1.0, 0.0),
        (-1.0, 0.0),
        (1.0, -0.0),
        (-1.0, -0.0),
        (1.0, 1.0),
        (-1.0, 1.0),
        (1.0, -1.0),
        (-1.0, -1.0),
        (1.7976931348623157e308, 5e-324),
        (5e-324, 1.7976931348623157e308),
        (1.7976931348623157e308, 1.7976931348623157e308),
        (1.0000000000000002, 1.0),
    ];

    /// <summary>
    /// The mixing constants of SplitMix64, which turns a counter into 64 bits that pass the usual statistical
    /// tests, so consecutive inputs are unrelated (Steele, Lea and Flood, "Fast splittable pseudorandom number
    /// generators", OOPSLA 2014).
    /// </summary>
    private const ulong Stride = 0x9E37_79B9_7F4A_7C15;

    private const ulong FirstMultiplier = 0xBF58_476D_1CE4_E5B9;

    private const ulong SecondMultiplier = 0x94D0_49BB_1331_11EB;

    /// <summary>The bits a double stores past its leading one, and the value that many bits up.</summary>
    private const ulong FractionBits = 0x001F_FFFF_FFFF_FFFF;

    private const double FractionScale = 9007199254740992.0;

    /// <summary>The bits of the largest finite double, and of the largest subnormal one.</summary>
    private const ulong LargestFiniteBits = 0x7FEF_FFFF_FFFF_FFFF;

    private const ulong LargestSubnormalBits = 0x000F_FFFF_FFFF_FFFF;

    /// <summary>
    /// The exponential's argument number <paramref name="counter"/>. Below -745.14 every result rounds to
    /// zero and above 709.79 every result is infinite, so the range stops a little outside both.
    /// </summary>
    public static double ForExponential(long counter)
    {
        var word = Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;

        return shape switch
        {
            <= 5 => -760.0 + (Fraction(payload) * 1469.78),
            6 or 7 => (Fraction(payload) * 2.0) - 1.0,
            8 or 9 => -745.2 + (Fraction(payload) * 37.0),
            10 => 709.0 + (Fraction(payload) * 0.78),
            11 => -760.0 + (Fraction(payload) * 15.0),
            12 or 13 => (Fraction(payload >> 6) - 0.5) * PowerOfTwo(-(int)(payload & 0x3F)),
            _ => ExponentialEdges[(int)(payload % (ulong)ExponentialEdges.Length)],
        };
    }

    /// <summary>
    /// A logarithm's argument number <paramref name="counter"/>: above zero and finite, which is every
    /// argument whose logarithm is a finite double.
    /// </summary>
    public static double ForLogarithm(long counter)
    {
        var word = Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;

        return shape switch
        {
            <= 5 => BitConverter.Int64BitsToDouble((long)((payload % LargestFiniteBits) + 1)),
            6 or 7 or 8 => 1.0 + ((Fraction(payload >> 6) - 0.5) * PowerOfTwo(-(int)(payload & 0x3F))),
            9 or 10 => BitConverter.Int64BitsToDouble((long)((payload % LargestSubnormalBits) + 1)),
            11 => PowerOfTwo((int)(payload % 2045) - 1021),
            12 or 13 => 0.5 + (Fraction(payload) * 1.5),
            _ => LogarithmEdges[(int)(payload % (ulong)LogarithmEdges.Length)],
        };
    }

    /// <summary>
    /// The power's pair number <paramref name="counter"/>: a base and an exponent the reference can answer,
    /// which is every finite base away from zero, with a whole exponent where the base is negative. The
    /// exponent is shaped against the base, since what a pair reaches depends on their product: most pairs
    /// land inside the range a double holds, and the rest overflow or underflow on purpose.
    /// </summary>
    public static (double Base, double Exponent) ForPower(long counter)
    {
        var word = Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;
        var other = Mixed(~(ulong)counter);

        switch (shape)
        {
            case <= 4:
                var ordinary = ForLogarithm(counter);
                return (ordinary, AnExponentAcrossTheRange(ordinary, other));
            case 5:
                return APairPastTheEndOfTheRange(payload);
            case 6 or 7:
                var negated = ForLogarithm(counter);
                return (-negated, AWholeNumber(AnExponentAcrossTheRange(negated, other)));
            case 8 or 9:
                var nearOne = 1.0 + ((Fraction(payload >> 6) - 0.5) * PowerOfTwo(-(int)(payload & 0x3F)));
                return (nearOne, AnExponentAcrossTheRange(nearOne, other));
            case 10:
                return APairWithASubnormalResult(payload);
            case 11:
                var whole = ForLogarithm(counter);
                return (whole, AWholeNumber(AnExponentAcrossTheRange(whole, other)));
            case 12 or 13:
                var subnormal = BitConverter.Int64BitsToDouble((long)((payload % LargestSubnormalBits) + 1));
                return (subnormal, (Fraction(other) * 2.0) - 1.0);
            default:
                return PowerEdges[(int)(payload % (ulong)PowerEdges.Length)];
        }
    }

    /// <summary>
    /// A trigonometric argument number <paramref name="counter"/>: any finite double, since every one of them
    /// has a sine and a cosine. The sweep covers the sizes a game reaches and the ones that make the
    /// reduction work for its answer: the first quarter turn, a few turns either side of zero, angles within
    /// a few last places of a multiple of a quarter turn at every size, tiny and subnormal angles, and
    /// angles up to the largest double.
    /// </summary>
    public static double ForAngle(long counter)
    {
        var word = Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;
        var sign = ((payload >> 59) & 1UL) == 0UL ? 1.0 : -1.0;

        return shape switch
        {
            <= 2 => sign * (Fraction(payload) * 25.132741228718345),
            3 or 4 => sign * (Fraction(payload) * 1.5707963267948966),
            5 or 6 => sign * AnAngleBesideAQuarterTurn(payload),
            7 or 8 or 9 => sign * ((Fraction(payload >> 11) + 1.0) * PowerOfTwo((int)(payload % 2045) - 1021)),
            10 or 11 => sign * (Fraction(payload >> 6) * PowerOfTwo(-(int)(payload & 0x3F))),
            12 => sign * BitConverter.Int64BitsToDouble((long)((payload % LargestSubnormalBits) + 1)),
            13 => sign * BitConverter.Int64BitsToDouble((long)((payload % LargestFiniteBits) + 1)),
            _ => TrigonometryEdges[(int)(payload % (ulong)TrigonometryEdges.Length)],
        };
    }

    /// <summary>
    /// An angle within four last places of one of <see cref="NearQuarterTurns"/>, on either side of it, so
    /// the sweep covers the hardest reductions there are and the tangents nearest a pole.
    /// </summary>
    private static double AnAngleBesideAQuarterTurn(ulong word)
    {
        var chosen = NearQuarterTurns[(int)(word % (ulong)NearQuarterTurns.Length)];
        var places = (long)((word >> 6) % 9UL) - 4L;

        return BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(chosen) + places);
    }

    /// <summary>
    /// An arc sine or arc cosine argument number <paramref name="counter"/>, which is any double from -1 to
    /// 1. The sweep covers what those two have to work with: arguments within four last places of the ends
    /// of the domain, where a last place of the argument is tens of millions of last places of the answer;
    /// one less a distance at every scale, which is where the square root of one less the square spends its
    /// leading bits; tiny and subnormal arguments, whose arc sine is the argument itself; and every doubling
    /// below one.
    /// </summary>
    public static double ForUnitRange(long counter)
    {
        var word = Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;
        var sign = ((payload >> 59) & 1UL) == 0UL ? 1.0 : -1.0;

        return shape switch
        {
            <= 4 => sign * Fraction(payload),
            5 or 6 => sign * ADoubleJustInsideTheDomain(payload),
            7 or 8 => sign * (1.0 - (Fraction(payload >> 6) * PowerOfTwo(-(int)(payload % 54) - 1))),
            9 or 10 => sign * (Fraction(payload >> 6) * PowerOfTwo(-(int)(payload & 0x3F))),
            11 => sign * BitConverter.Int64BitsToDouble((long)((payload % LargestSubnormalBits) + 1)),
            12 or 13 => sign * ((Fraction(payload >> 11) + 1.0) * PowerOfTwo(-(int)(payload % 1022) - 1)),
            _ => UnitRangeEdges[(int)(payload % (ulong)UnitRangeEdges.Length)],
        };
    }

    /// <summary>
    /// An arc tangent pair number <paramref name="counter"/>: a height and a breadth, never both zero and
    /// never infinite, which is every pair the reference answers. The two signs come from the pair's own
    /// bits, so all four quadrants appear in every shape below. The sweep covers what the quotient of the
    /// legs does: ratios that overflow and underflow, legs within four last places of each other, where the
    /// reduction turns the ratio over, a subnormal leg against an ordinary one, and the axes.
    /// </summary>
    public static (double Y, double X) ForDirection(long counter)
    {
        var word = Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;
        var other = Mixed(~(ulong)counter);
        var up = ((payload >> 59) & 1UL) == 0UL ? 1.0 : -1.0;
        var across = ((payload >> 58) & 1UL) == 0UL ? 1.0 : -1.0;

        switch (shape)
        {
            case <= 5:
                return (up * AnyMagnitude(payload), across * AnyMagnitude(other));
            case 6 or 7:
                var share = Fraction(payload);
                return (up * share, across * (1.0 - share));
            case 8 or 9:
                var leg = AnyMagnitude(payload);
                return (up * leg, across * ANeighbouringLeg(leg, other));
            case 10 or 11:
                var subnormal = BitConverter.Int64BitsToDouble((long)((payload % LargestSubnormalBits) + 1));
                return (up * subnormal, across * AnyMagnitude(other));
            case 12:
                return (payload & 1UL) == 0UL
                    ? (up * 0.0, across * AnyMagnitude(other))
                    : (up * AnyMagnitude(other), across * 0.0);
            case 13:
                return (up * PowerOfTwo((int)(payload % 2045) - 1022),
                    across * PowerOfTwo((int)(other % 2045) - 1022));
            default:
                return DirectionEdges[(int)(payload % (ulong)DirectionEdges.Length)];
        }
    }

    /// <summary>
    /// A double within four last places of one end of the arc sine's domain, on the inside of it: there the
    /// answer is a quarter turn less an angle the argument barely pins down, since the square root of one
    /// less the square is all that carries it.
    /// </summary>
    private static double ADoubleJustInsideTheDomain(ulong word) =>
        BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(1.0) - (long)(word % 5UL));

    /// <summary>
    /// A positive double at any size the range holds but its two ends, from two to the minus 1021 up to two
    /// to the 1022, so a few last places either side of it are still finite and normal.
    /// </summary>
    private static double AnyMagnitude(ulong word) =>
        (Fraction(word >> 11) + 1.0) * PowerOfTwo((int)(word % 2043) - 1021);

    /// <summary>
    /// A double within four last places of <paramref name="leg"/>, which puts the pair as near a diagonal as
    /// a double comes. That is where the reduction swaps which leg the ratio is taken over, so the answer
    /// has to come out the same from both sides of the swap.
    /// </summary>
    private static double ANeighbouringLeg(double leg, ulong word) =>
        BitConverter.Int64BitsToDouble(
            BitConverter.DoubleToInt64Bits(leg) + ((long)((word >> 6) % 9UL) - 4L));

    /// <summary>
    /// An exponent that takes <paramref name="theBase"/> anywhere across the range a double holds: a third
    /// of the pairs overflow or underflow, and the rest land on a finite result, down to the subnormal ones.
    /// The reach is the size of the base's own logarithm divided into 540, which is as far as the estimate
    /// below can be trusted to keep the product inside the 1100 the reference's exponential will answer.
    /// </summary>
    private static double AnExponentAcrossTheRange(double theBase, ulong word) =>
        ((Fraction(word) * 2.0) - 1.0) * (540.0 / RoughLogarithmSize(theBase));

    /// <summary>
    /// How large the logarithm of <paramref name="theBase"/> is, within a factor of two either way, from its
    /// bits alone, so no logarithm is needed to shape an argument. Beside one the distance from one is the
    /// estimate, which is what gives a base there the huge exponent its power needs to be worth measuring;
    /// further out the exponent field carries it, and the mantissa is worth half a doubling on average.
    /// </summary>
    private static double RoughLogarithmSize(double theBase)
    {
        var distance = theBase > 1.0 ? theBase - 1.0 : 1.0 - theBase;
        if (distance == 0.0)
        {
            return 1.0;   // one to any power is one, so the exponent has nothing to reach
        }

        if (distance < 0.5)
        {
            return distance;
        }

        var exponent = (int)((BitConverter.DoubleToInt64Bits(theBase) >> 52) & 0x7FF) - 1023;
        return ((exponent < 0 ? -exponent : exponent) * 0.6931471805599453) + 0.3465735902799727;
    }

    /// <summary>
    /// A pair whose result is past an end of the range: an exact doubling as the base, and the exponent that
    /// takes it to a chosen power of two between two to the 1024, the first result there is no double for,
    /// and two to the minus 1424, which is far under the smallest double above zero. Only an exact base makes
    /// the end a pair lands past something the generator can choose, since the rest of its reach is estimated.
    /// </summary>
    private static (double Base, double Exponent) APairPastTheEndOfTheRange(ulong word)
    {
        var doublings = (int)(word % 52UL) + 1;
        var target = 1024.0 + ((word >> 6) % 400UL);

        return (PowerOfTwo(doublings), ((word >> 20) & 1UL) == 0UL ? target / doublings : -target / doublings);
    }

    /// <summary>
    /// A base of an exact halving and the exponent that lands its power among the subnormal results, right
    /// beside a power of two, where rounding to the nearest double is hardest and a last place is widest.
    /// </summary>
    private static (double Base, double Exponent) APairWithASubnormalResult(ulong word)
    {
        var halvings = (int)(word % 52UL) + 1;
        var target = 1022.0 + (word >> 6) % 53UL;

        return (PowerOfTwo(-halvings), target / halvings);
    }

    /// <summary>
    /// <paramref name="value"/> with everything below the point dropped, which is how a negative base gets
    /// the whole exponent it needs to have a power at all. The exponents this shapes are the ones
    /// <see cref="AnExponentAcrossTheRange"/> gives: at most 540 over the smallest step beside one, or five
    /// times ten to the eighteen, so the conversion stays inside what a long holds.
    /// </summary>
    private static double AWholeNumber(double value) => (long)value;

    /// <summary>A value in [0, 1) from <paramref name="bits"/>, to the full precision of a double.</summary>
    private static double Fraction(ulong bits) => (bits & FractionBits) / FractionScale;

    /// <summary>Two raised to a whole <paramref name="exponent"/> between -1022 and 1023.</summary>
    private static double PowerOfTwo(int exponent) =>
        BitConverter.Int64BitsToDouble((long)(exponent + 1023) << 52);

    /// <summary>The 64 bits argument number <paramref name="counter"/> is shaped from.</summary>
    internal static ulong Mixed(ulong counter)
    {
        // Mixing modulo 2^64: here the wrap is the arithmetic, not a quantity that could overflow.
        unchecked
        {
            var word = counter * Stride;
            word = (word ^ (word >> 30)) * FirstMultiplier;
            word = (word ^ (word >> 27)) * SecondMultiplier;

            return word ^ (word >> 31);
        }
    }
}
