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

    /// <summary>A value in [0, 1) from <paramref name="bits"/>, to the full precision of a double.</summary>
    private static double Fraction(ulong bits) => (bits & FractionBits) / FractionScale;

    /// <summary>Two raised to a whole <paramref name="exponent"/> between -1022 and 1023.</summary>
    private static double PowerOfTwo(int exponent) =>
        BitConverter.Int64BitsToDouble((long)(exponent + 1023) << 52);

    private static ulong Mixed(ulong counter)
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
