// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Economicon.Core;

public static partial class DMath
{
    // The two ends of what the exponential answers, at the scale a logarithm is held at here: the same two
    // facts Exp states in 2⁻³² steps, found by walking the function one 2⁻⁹⁶ step at a time, because the
    // argument here is a product and lands between Exp's steps rather than on them
    // (work/m1-fixed-math/progress.md, T14). Each is the two halves of a 128-bit value, as the logarithm of
    // two is, because an Int128 cannot be a const.
    private const ulong LargestLogarithmHigh = 0x0000_0015_7CD0_E702UL;

    private const ulong LargestLogarithmLow = 0x681F_BBCC_68AF_0BCFUL;

    private const ulong SmallestLogarithmHigh = 0x0000_0016_DFB5_16F2UL;

    private const ulong SmallestLogarithmLow = 0x0BBE_AF24_065A_2698UL;

    // Past this many bits between the logarithm's whole 2⁻⁶⁴ steps and the exponent, their product is past
    // both ends above whatever its low bits hold, and only its sign is left to decide. The further end is
    // 22.874 at 2⁻⁹⁶, which is 101 bits, so 69 once the logarithm's low word is set aside; two factors of
    // 71 bits between them multiply to at least 2⁶⁹, and two of 70 to under 2⁷⁰, which still leaves the
    // product below inside a 128-bit value.
    private const int BitsTheEndsOfTheExponentialLeave = 70;

    /// <summary>
    /// <paramref name="value"/> raised to the power of <paramref name="exponent"/>: e to the power of the
    /// exponent times the logarithm (MPFR, section 4.21), exact at an exponent of zero and of one.
    /// </summary>
    /// <remarks>
    /// The error grows with the exponent as well as with the result, because the logarithm's own error is
    /// multiplied by the exponent before e is raised to it. The result is within one unit of the last place
    /// (2⁻³²) of the true one, plus the result's own size times the exponent's over 2⁶⁵ - at most 2⁻³⁴ of
    /// the result over the whole range, the exponent being at most 2³¹. Measured over 100,000 pairs the
    /// worst was 142,444,144 steps on a result of 5,664,270,449,055,626,566, which is 2⁻³⁵ of it
    /// (work/m1-fixed-math/progress.md, T14).
    /// <para>
    /// The small end answers rather than throwing, as <see cref="Exp"/>'s does: a result under half a step
    /// has zero as the nearest value a <see cref="Fixed64"/> holds. The large end has no such answer.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="value"/> is negative. A negative base has no real power at a fractional exponent,
    /// and a <see cref="Fixed64"/> exponent is fractional in general.
    /// </exception>
    /// <exception cref="DivideByZeroException">
    /// <paramref name="value"/> is zero and <paramref name="exponent"/> is negative, which asks for one
    /// over zero.
    /// </exception>
    /// <exception cref="OverflowException">
    /// The result is outside the range a <see cref="Fixed64"/> holds.
    /// </exception>
    public static Fixed64 Pow(Fixed64 value, Fixed64 exponent)
    {
        if (value.Raw < 0)
        {
            ThrowPowOutsideItsDomain(nameof(value));
        }

        // Zero is the one base with no logarithm, so it is answered apart. A base of one needs no such
        // case: its logarithm is exactly zero, and the exponential of zero is exactly one.
        if (value.Raw == 0)
        {
            return ZeroToThePowerOf(exponent.Raw);
        }

        var logarithm = LogarithmOf(value.Raw);
        var magnitude = (UInt128)Int128.Abs(logarithm);

        // The lowest exponent's distance from zero is 2⁶³, which no long holds, so it is taken unsigned:
        // negating it wraps to the bit pattern that reads as 2⁶³.
        var steps = (ulong)(exponent.Raw < 0 ? unchecked(-exponent.Raw) : exponent.Raw);
        var belowOne = (logarithm < 0) != (exponent.Raw < 0);

        if (BitsOf((ulong)(magnitude >> 64)) + BitsOf(steps) > BitsTheEndsOfTheExponentialLeave)
        {
            if (!belowOne)
            {
                ThrowPowOverflowed();
            }

            return Fixed64.Zero;
        }

        var product = ScaledByTheExponent(magnitude, steps);
        var exponentTimesLogarithm = belowOne ? -(Int128)product : (Int128)product;

        if (exponentTimesLogarithm > (Int128)new UInt128(LargestLogarithmHigh, LargestLogarithmLow))
        {
            ThrowPowOverflowed();
        }

        if (exponentTimesLogarithm < -(Int128)new UInt128(SmallestLogarithmHigh, SmallestLogarithmLow))
        {
            return Fixed64.Zero;
        }

        return ExponentialOf(exponentTimesLogarithm);
    }

    /// <summary>
    /// Zero raised to the power whose raw count of 2⁻³² steps is <paramref name="exponentRaw"/>: zero to a
    /// positive power, one to the zeroth as every power function has it, and one over zero below that.
    /// </summary>
    private static Fixed64 ZeroToThePowerOf(long exponentRaw)
    {
        if (exponentRaw < 0)
        {
            ThrowPowOfZeroToANegativePower();
        }

        return exponentRaw == 0 ? Fixed64.One : Fixed64.Zero;
    }

    /// <summary>
    /// The distance from zero of a logarithm counted in 2⁻⁹⁶ steps, times an exponent counted in 2⁻³²
    /// steps, back in 2⁻⁹⁶ steps. The caller has to have ruled out a pair whose product would not fit.
    /// </summary>
    /// <remarks>
    /// The two are multiplied a word at a time because all 96 of the logarithm's fraction bits times the
    /// exponent's 63 would be past what a 128-bit value holds. The high word's product carries the scale
    /// and the low word's carries the rounding, half a step of 2⁻⁹⁶ - 33 bits below anything the answer can
    /// show, and added rather than dropped only so the one rounding here leans neither way.
    /// </remarks>
    private static UInt128 ScaledByTheExponent(UInt128 logarithm, ulong exponentSteps) =>
        (((UInt128)(ulong)(logarithm >> 64) * exponentSteps) << FractionBits)
        + ((((UInt128)(ulong)logarithm * exponentSteps) + (UInt128.One << (FractionBits - 1)))
            >> FractionBits);

    private static int BitsOf(ulong value) => 64 - BitOperations.LeadingZeroCount(value);

    // The parameter name is passed in rather than written here, as DMath's other guards do it: the name an
    // ArgumentOutOfRangeException carries has to be a parameter of the method that throws it.
    [DoesNotReturn]
    private static void ThrowPowOutsideItsDomain(string parameter) =>
        throw new ArgumentOutOfRangeException(
            parameter,
            "DMath Pow is defined for a base at or above zero: a negative base has no real power at a "
            + "fractional exponent, and a Fixed64 exponent is fractional in general.");

    [DoesNotReturn]
    private static void ThrowPowOfZeroToANegativePower() =>
        throw new DivideByZeroException(
            "DMath Pow of zero to a negative power asks for one over zero, which no value stands for.");

    [DoesNotReturn]
    private static void ThrowPowOverflowed() =>
        throw new OverflowException(
            "DMath Pow overflowed: the base to that power is outside the range a Fixed64 holds, which "
            + "reaches about 2.1 billion.");
}
