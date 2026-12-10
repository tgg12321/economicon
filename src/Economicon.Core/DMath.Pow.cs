// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Economicon.Core;

public static partial class DMath
{
    // Past this many bits between the logarithm's whole 2⁻⁶⁴ steps and the exponent, their product is past
    // both ends of what the exponential answers whatever its low bits hold, so only its sign is left to
    // decide - and the product cannot be formed anyway, which is the other reason the two sizes are looked
    // at first. Two factors of 71 bits between them multiply to at least 2⁶⁹, which is 32 once the
    // logarithm's low word is put back, well past either end; two of 70 multiply to under 2⁷⁰, which leaves
    // the product inside a 128-bit value. Anything higher than 70 would also be safe, just slower; 69 is
    // not, and turns pairs away that the function answers (work/m1-fixed-math/progress.md, T14).
    private const int BitsTheEndsOfTheExponentialLeave = 70;

    /// <summary>
    /// <paramref name="value"/> raised to the power of <paramref name="exponent"/>: e to the power of the
    /// exponent times the logarithm (MPFR, section 4.21), exact at an exponent of zero and of one.
    /// </summary>
    /// <remarks>
    /// The error grows with the exponent as well as with the result, because the logarithm's own error is
    /// multiplied by the exponent before e is raised to it. The result is within <see cref="Exp"/>'s own one
    /// unit of the last place (2⁻³²) of the true one, plus the result's own size times the exponent's over
    /// 2⁶⁴, which is that multiplication - at most 2⁻³³ of the result over the whole range, the exponent
    /// being at most 2³¹. Measured over 100,000 pairs the worst was 142,444,144 steps on a result of
    /// 5,664,270,449,055,626,566, which is 2⁻³⁵ of it (work/m1-fixed-math/progress.md, T14).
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
        if (!TryPow(value, exponent, out var power))
        {
            ThrowPowFailed(nameof(value), value.Raw);
        }

        return power;
    }

    /// <summary>
    /// <see cref="Pow"/> for a caller that may not throw: false, and a power of zero, where that one throws.
    /// A negative <paramref name="value"/> is the base with no real power; a zero one is the one over zero;
    /// any other failure is a result outside the range.
    /// </summary>
    public static bool TryPow(Fixed64 value, Fixed64 exponent, out Fixed64 power)
    {
        power = Fixed64.Zero;
        if (value.Raw < 0)
        {
            return false;
        }

        // Zero is the one base with no logarithm, so it is answered apart: zero to a positive power, one to
        // the zeroth as every power function has it, and one over zero below that. A base of one needs no
        // such case: its logarithm is exactly zero, and the exponential of zero is exactly one.
        if (value.Raw == 0)
        {
            power = exponent.Raw == 0 ? Fixed64.One : Fixed64.Zero;
            return exponent.Raw >= 0;
        }

        var logarithm = LogarithmOf(value.Raw);
        var magnitude = (UInt128)Int128.Abs(logarithm);

        // The lowest exponent's distance from zero is 2⁶³, which no long holds, so it is taken unsigned:
        // negating it wraps to the bit pattern that reads as 2⁶³.
        var steps = (ulong)(exponent.Raw < 0 ? unchecked(-exponent.Raw) : exponent.Raw);
        var belowOne = (logarithm < 0) != (exponent.Raw < 0);

        // Both sizes together already settle it: the product is past both ends of what the exponential
        // answers, so the sign is the whole answer - a result past the top of the range, or one so far
        // under half a step that zero is the nearest value.
        if (BitsOf((ulong)(magnitude >> 64)) + BitsOf(steps) > BitsTheEndsOfTheExponentialLeave)
        {
            return belowOne;
        }

        var product = (Int128)ScaledByTheExponent(magnitude, steps);

        return TryExponentialOf(belowOne ? -product : product, out power);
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

    // Pow fails in three ways and the base says which. The parameter name is passed in rather than written
    // here, as DMath's other guards do it: the name an ArgumentOutOfRangeException carries has to be a
    // parameter of the method that throws it.
    [DoesNotReturn]
    private static void ThrowPowFailed(string parameter, long valueRaw)
    {
        if (valueRaw < 0)
        {
            throw new ArgumentOutOfRangeException(
                parameter,
                "DMath Pow is defined for a base at or above zero: a negative base has no real power at a "
                + "fractional exponent, and a Fixed64 exponent is fractional in general.");
        }

        if (valueRaw == 0)
        {
            throw new DivideByZeroException(
                "DMath Pow of zero to a negative power asks for one over zero, which no value stands for.");
        }

        ThrowExponentialOverflowed("Pow");
    }
}
