// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The arguments the accuracy and fingerprint tests put through the library's <c>float</c> functions. Built
/// the same way as <see cref="Arguments"/>, over the range and the edges a <c>float</c> has of its own: the
/// ends of its finite results, subnormal arguments and results, the arguments either side of one where a
/// logarithm's parts cancel, and angles within a few last places of a multiple of a quarter turn at every
/// size a <c>float</c> reaches. From bit patterns and arithmetic alone, so no runtime mathematics reaches an
/// argument, and in the same order on every machine.
/// </summary>
internal static class SingleArguments
{
    /// <summary>
    /// Arguments of the exponential worth naming: the two sides of the largest finite result and of the
    /// smallest result above zero, the two sides of the smallest normal result, zero, one and the logarithm
    /// of two, and arguments so small the result is one.
    /// </summary>
    private static readonly float[] ExponentialEdges =
    [
        0.0f,
        -0.0f,
        1.0f,
        -1.0f,
        88.72283f,
        88.722824f,
        -103.97208f,
        -103.972084f,
        -87.33655f,
        -87.33654f,
        0.6931472f,
        -0.6931472f,
        1.4012985e-45f,
        -1.4012985e-45f,
        1e-30f,
        -1e-30f,
    ];

    /// <summary>
    /// Arguments of the logarithms worth naming: one and the floats either side of it, the ends of what a
    /// float holds, the two sides of the square root of two where the mantissa reduction changes which way
    /// it goes, and powers of ten.
    /// </summary>
    private static readonly float[] LogarithmEdges =
    [
        1.0f,
        0.99999994f,
        1.0000001f,
        1.4012985e-45f,
        2.8025969e-45f,
        1.1754944e-38f,
        1.1754942e-38f,
        3.4028235e+38f,
        1.4142135f,
        1.4142134f,
        0.70710677f,
        0.7071067f,
        10.0f,
        1e+22f,
        1e-15f,
        0.5f,
    ];

    /// <summary>
    /// Pairs the power is worth naming: whole powers that come out exact, the cube of a negative base and
    /// the square that cancels its sign, a base one last place either side of one against an exponent large
    /// enough to be felt, an exponent too large for its parity to be read, the ends of what a float holds,
    /// the smallest result above zero and the first pair either side of it, and a root.
    /// </summary>
    private static readonly (float Base, float Exponent)[] PowerEdges =
    [
        (2.0f, 3.0f),
        (-2.0f, 3.0f),
        (-2.0f, 2.0f),
        (10.0f, 10.0f),
        (1.0000001f, 1e+7f),
        (0.99999994f, 1e+7f),
        (-1.0f, 1e+30f),
        (-0.5f, 101.0f),
        (3.4028235e+38f, 1.0f),
        (1.1754944e-38f, 0.5f),
        (1.4012985e-45f, 1.0f),
        (2.0f, -149.0f),
        (2.0f, -150.0f),
        (2.0f, 128.0f),
        (0.5f, 149.0f),
        (3.0f, 0.5f),
    ];

    /// <summary>
    /// Angles worth naming: the signed zeros, the float nearest a quarter turn and its neighbours, the
    /// halves and whole turns either side of them, the smallest angle above zero, and the largest finite
    /// angle each way round.
    /// </summary>
    private static readonly float[] TrigonometryEdges =
    [
        0.0f,
        -0.0f,
        1.5707964f,
        1.5707965f,
        1.5707963f,
        0.7853982f,
        3.1415927f,
        4.712389f,
        6.2831855f,
        1.4012985e-45f,
        1e-30f,
        3.4028235e+38f,
        -3.4028235e+38f,
        25.132742f,
        1e+22f,
        -1e+22f,
    ];

    /// <summary>
    /// Arguments of the arc cosine worth naming: the signed zeros, the ends of the domain and the floats
    /// just inside them, the halves, the cosine of an eighth and of a sixth of a turn, the float one last
    /// place below a half, the smallest argument above zero, and a tenth.
    /// </summary>
    private static readonly float[] UnitRangeEdges =
    [
        0.0f,
        -0.0f,
        1.0f,
        -1.0f,
        0.99999994f,
        -0.99999994f,
        0.9999999f,
        0.5f,
        -0.5f,
        0.49999997f,
        0.70710677f,
        0.8660254f,
        1.4012985e-45f,
        -1.4012985e-45f,
        1e-30f,
        0.1f,
    ];

    /// <summary>A quarter turn, to the precision a double carries it.</summary>
    private const double QuarterTurn = 1.5707963267948966;

    /// <summary>The bits a float stores past its leading one, and the value that many bits up.</summary>
    private const uint FractionBits = 0x007F_FFFF;

    private const float FractionScale = 8388608.0f;

    /// <summary>The bits of the largest finite float, and of the largest subnormal one.</summary>
    private const uint LargestFiniteBits = 0x7F7F_FFFF;

    private const uint LargestSubnormalBits = 0x007F_FFFF;

    /// <summary>
    /// The exponential's argument number <paramref name="counter"/>. Below -103.98 every result rounds to
    /// zero, and the range stops just under 88.73, the last argument with a finite result, since an infinite
    /// one has no error to measure.
    /// </summary>
    public static float ForExponential(long counter)
    {
        var word = Arguments.Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;

        return shape switch
        {
            <= 5 => -110.0f + (Fraction(payload) * 198.72f),
            6 or 7 => (Fraction(payload) * 2.0f) - 1.0f,
            8 or 9 => -104.5f + (Fraction(payload) * 18.0f),
            10 => 88.0f + (Fraction(payload) * 0.72f),
            11 => -110.0f + (Fraction(payload) * 8.0f),
            12 or 13 => (Fraction(payload >> 6) - 0.5f) * PowerOfTwo(-(int)(payload & 0x1F)),
            _ => ExponentialEdges[(int)(payload % (ulong)ExponentialEdges.Length)],
        };
    }

    /// <summary>
    /// A logarithm's argument number <paramref name="counter"/>: above zero and finite, which is every
    /// argument whose logarithm is a finite float.
    /// </summary>
    public static float ForLogarithm(long counter)
    {
        var word = Arguments.Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;

        return shape switch
        {
            <= 5 => BitConverter.Int32BitsToSingle((int)((payload % LargestFiniteBits) + 1)),
            6 or 7 or 8 => 1.0f + ((Fraction(payload >> 6) - 0.5f) * PowerOfTwo(-(int)(payload & 0x1F))),
            9 or 10 => BitConverter.Int32BitsToSingle((int)((payload % LargestSubnormalBits) + 1)),
            11 => PowerOfTwo((int)(payload % 252) - 125),
            12 or 13 => 0.5f + (Fraction(payload) * 1.5f),
            _ => LogarithmEdges[(int)(payload % (ulong)LogarithmEdges.Length)],
        };
    }

    /// <summary>
    /// The power's pair number <paramref name="counter"/>: a base and an exponent the reference can answer,
    /// which is every finite base away from zero, with a whole exponent where the base is negative. The
    /// exponent is shaped against the base, so most pairs land inside the range a float holds and the rest
    /// overflow or underflow on purpose.
    /// </summary>
    public static (float Base, float Exponent) ForPower(long counter)
    {
        var word = Arguments.Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;
        var other = Arguments.Mixed(~(ulong)counter);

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
                var nearOne = 1.0f + ((Fraction(payload >> 6) - 0.5f) * PowerOfTwo(-(int)(payload & 0x1F)));
                return (nearOne, AnExponentAcrossTheRange(nearOne, other));
            case 10:
                return APairWithASubnormalResult(payload);
            case 11:
                var whole = ForLogarithm(counter);
                return (whole, AWholeNumber(AnExponentAcrossTheRange(whole, other)));
            case 12 or 13:
                var subnormal = BitConverter.Int32BitsToSingle((int)((payload % LargestSubnormalBits) + 1));
                return (subnormal, (Fraction(other) * 2.0f) - 1.0f);
            default:
                return PowerEdges[(int)(payload % (ulong)PowerEdges.Length)];
        }
    }

    /// <summary>
    /// A trigonometric argument number <paramref name="counter"/>: any finite float, since every one of them
    /// has a sine and a cosine. The sweep covers the sizes a game reaches and the ones that make the
    /// reduction work for its answer: the first quarter turn, a few turns either side of zero, angles within
    /// a few last places of a multiple of a quarter turn at every size, tiny and subnormal angles, and
    /// angles up to the largest float.
    /// </summary>
    public static float ForAngle(long counter)
    {
        var word = Arguments.Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;
        var sign = ((payload >> 55) & 1UL) == 0UL ? 1.0f : -1.0f;

        return shape switch
        {
            <= 2 => sign * (Fraction(payload) * 25.132742f),
            3 or 4 => sign * (Fraction(payload) * 1.5707964f),
            5 or 6 => sign * AnAngleBesideAQuarterTurn(payload),
            7 or 8 or 9 => sign * ((Fraction(payload >> 11) + 1.0f) * PowerOfTwo((int)(payload % 252) - 125)),
            10 or 11 => sign * (Fraction(payload >> 6) * PowerOfTwo(-(int)(payload & 0x1F))),
            12 => sign * BitConverter.Int32BitsToSingle((int)((payload % LargestSubnormalBits) + 1)),
            13 => sign * BitConverter.Int32BitsToSingle((int)((payload % LargestFiniteBits) + 1)),
            _ => TrigonometryEdges[(int)(payload % (ulong)TrigonometryEdges.Length)],
        };
    }

    /// <summary>
    /// An arc cosine argument number <paramref name="counter"/>, which is any float from -1 to 1. The sweep
    /// covers what the arc cosine has to work with: arguments within four last places of the ends of the
    /// domain, where a last place of the argument is thousands of last places of the answer; one less a
    /// distance at every scale, which is where the square root of one less the square spends its leading
    /// bits; tiny and subnormal arguments; and every doubling below one.
    /// </summary>
    public static float ForUnitRange(long counter)
    {
        var word = Arguments.Mixed((ulong)counter);
        var shape = word & 0xF;
        var payload = word >> 4;
        var sign = ((payload >> 55) & 1UL) == 0UL ? 1.0f : -1.0f;

        return shape switch
        {
            <= 4 => sign * Fraction(payload),
            5 or 6 => sign * ASingleJustInsideTheDomain(payload),
            7 or 8 => sign * (1.0f - (Fraction(payload >> 6) * PowerOfTwo(-(int)(payload % 25) - 1))),
            9 or 10 => sign * (Fraction(payload >> 6) * PowerOfTwo(-(int)(payload & 0x1F))),
            11 => sign * BitConverter.Int32BitsToSingle((int)((payload % LargestSubnormalBits) + 1)),
            12 or 13 => sign * ((Fraction(payload >> 11) + 1.0f) * PowerOfTwo(-(int)(payload % 126) - 1)),
            _ => UnitRangeEdges[(int)(payload % (ulong)UnitRangeEdges.Length)],
        };
    }

    /// <summary>
    /// An angle within four last places of the float nearest a multiple of a quarter turn, at a size
    /// anywhere from a thirtieth doubling below one up to two to the 93. The multiple is taken in double,
    /// whose last place there is a thousand-millionth of a float's, and scaled by a power of two, which is
    /// exact, so the angle really is the nearest float to a quarter turn of that size.
    /// </summary>
    private static float AnAngleBesideAQuarterTurn(ulong word)
    {
        var multiple = (float)(((word % 16777216UL) + 1UL) * QuarterTurn)
            * PowerOfTwo((int)((word >> 24) % 100UL) - 30);
        var places = (int)((word >> 34) % 9UL) - 4;

        return BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(multiple) + places);
    }

    /// <summary>
    /// A float within four last places of one end of the arc cosine's domain, on the inside of it: there the
    /// answer is a quarter turn less an angle the argument barely pins down, since the square root of one
    /// less the square is all that carries it.
    /// </summary>
    private static float ASingleJustInsideTheDomain(ulong word) =>
        BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(1.0f) - (int)(word % 5UL));

    /// <summary>
    /// An exponent that takes <paramref name="theBase"/> anywhere across the range a float holds: a third of
    /// the pairs overflow or underflow, and the rest land on a finite result, down to the subnormal ones.
    /// The reach is the size of the base's own logarithm divided into 110, a little past the 104 that spans
    /// every float result.
    /// </summary>
    private static float AnExponentAcrossTheRange(float theBase, ulong word) =>
        ((Fraction(word) * 2.0f) - 1.0f) * (110.0f / RoughLogarithmSize(theBase));

    /// <summary>
    /// How large the logarithm of <paramref name="theBase"/> is, within a factor of two either way, from its
    /// bits alone, so no logarithm is needed to shape an argument. Beside one the distance from one is the
    /// estimate, which is what gives a base there the huge exponent its power needs to be worth measuring;
    /// further out the exponent field carries it, and the mantissa is worth half a doubling on average.
    /// </summary>
    private static float RoughLogarithmSize(float theBase)
    {
        var distance = theBase > 1.0f ? theBase - 1.0f : 1.0f - theBase;
        if (distance == 0.0f)
        {
            return 1.0f;   // one to any power is one, so the exponent has nothing to reach
        }

        if (distance < 0.5f)
        {
            return distance;
        }

        var exponent = ((BitConverter.SingleToInt32Bits(theBase) >> 23) & 0xFF) - 127;
        return ((exponent < 0 ? -exponent : exponent) * 0.6931472f) + 0.34657359f;
    }

    /// <summary>
    /// A pair whose result is past an end of the range: an exact doubling as the base, and the exponent that
    /// takes it to a chosen power of two between two to the 128, the first result there is no float for, and
    /// two to the minus 328, which is far under the smallest float above zero. Only an exact base makes the
    /// end a pair lands past something the generator can choose, since the rest of its reach is estimated.
    /// </summary>
    private static (float Base, float Exponent) APairPastTheEndOfTheRange(ulong word)
    {
        var doublings = (int)(word % 23UL) + 1;
        var target = 128.0f + ((word >> 6) % 200UL);

        return (PowerOfTwo(doublings), ((word >> 20) & 1UL) == 0UL ? target / doublings : -target / doublings);
    }

    /// <summary>
    /// A base of an exact halving and the exponent that lands its power among the subnormal results, right
    /// beside a power of two, where rounding to the nearest float is hardest and a last place is widest.
    /// </summary>
    private static (float Base, float Exponent) APairWithASubnormalResult(ulong word)
    {
        var halvings = (int)(word % 23UL) + 1;
        var target = 126.0f + ((word >> 6) % 24UL);

        return (PowerOfTwo(-halvings), target / halvings);
    }

    /// <summary>
    /// <paramref name="value"/> with everything below the point dropped, which is how a negative base gets
    /// the whole exponent it needs to have a power at all. Every float that large is already a whole number,
    /// so rounding the conversion back to a float keeps it one.
    /// </summary>
    private static float AWholeNumber(float value) => (long)value;

    /// <summary>A value in [0, 1) from <paramref name="bits"/>, to the full precision of a float.</summary>
    private static float Fraction(ulong bits) => (bits & FractionBits) / FractionScale;

    /// <summary>Two raised to a whole <paramref name="exponent"/> between -126 and 127.</summary>
    private static float PowerOfTwo(int exponent) => BitConverter.Int32BitsToSingle((exponent + 127) << 23);
}
