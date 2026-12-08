// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Economicon.Core;

public readonly partial struct Fixed64
{
    /// <summary>
    /// The quotient, rounded to the nearest step, a quotient exactly midway between two steps going to the
    /// even one.
    /// </summary>
    /// <exception cref="DivideByZeroException"><paramref name="right"/> is <see cref="Zero"/>.</exception>
    /// <exception cref="OverflowException">
    /// The rounded quotient is outside the range a <see cref="Fixed64"/> holds.
    /// </exception>
    // Marked for inlining as the multiply and the exact operations are: a million divides a tick go from
    // 13.1 ms to 11.7 ms at a plain call site, because the JIT declines this body at its default budget
    // (work/m1-fixed-math/progress.md, T4). The two throws live in their own methods, so only the hot path
    // is inlined and neither message is built here.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Fixed64 operator /(Fixed64 left, Fixed64 right)
    {
        if (right.Raw == 0)
        {
            ThrowDivideByZero();
        }

        // The magnitudes, with the sign put back at the end. Rounding to nearest with ties to even is
        // symmetric about zero, so it gives the same answer on the magnitude as on the signed value, and an
        // unsigned numerator is what lets the whole 96-bit dividend sit in a UInt128 with no sign to carry.
        var dividend = Magnitude(left.Raw);
        var divisor = Magnitude(right.Raw);

        // The left value's steps shifted up by 32 is the numerator: a quotient of two Q32.32 values has to
        // put the point back, and 2⁶³ shifted up by 32 needs 96 bits. UInt128.DivRem gets the quotient and
        // the remainder out of one division, where operator / and operator % are two divisions
        // (work/m1-fixed-math/progress.md, T4).
        var (quotient, remainder) = UInt128.DivRem((UInt128)dividend << 32, divisor);

        // Twice the remainder against the divisor, kept inside 64 bits: the remainder is below the divisor,
        // so the subtraction never wraps and no second 128-bit value is needed.
        var discarded = (ulong)remainder;
        var roundsUp = discarded > divisor - discarded
            || (discarded == divisor - discarded && ((ulong)quotient & 1) != 0);

        // The step is added in 128 bits, where a quotient of at most 2⁹⁵ has all the room it needs, so the
        // range below is tested on the magnitude the result will really have and nothing can carry out of a
        // 64-bit sum on the way.
        var magnitude = roundsUp ? quotient + UInt128.One : quotient;

        // The lowest value is 2⁶³ steps from zero and the highest 2⁶³ - 1, so a negative result reaches one
        // step further and the two ends have different limits; a check written on the magnitude alone would
        // throw on the lowest value. The comparison is 128-bit, which is also what rules out a quotient too
        // wide for a long at all.
        var negative = (left.Raw ^ right.Raw) < 0;
        if (magnitude > (negative ? (UInt128)1 << 63 : (UInt128)long.MaxValue))
        {
            ThrowOverflow("divide");
        }

        // The lowest value's magnitude is 2⁶³, whose two's complement negation is itself, so this one
        // negation covers that end too.
        var raw = (long)(ulong)magnitude;

        return FromRaw(negative ? unchecked(-raw) : raw);
    }

    // The distance from zero, as an unsigned count of steps. The lowest value's distance is 2⁶³, which no
    // long holds, so it is taken unsigned: negating it wraps to the bit pattern that reads as 2⁶³.
    private static ulong Magnitude(long raw) => (ulong)(raw < 0 ? unchecked(-raw) : raw);

    [DoesNotReturn]
    private static void ThrowDivideByZero() =>
        throw new DivideByZeroException("Fixed64 divide by zero: the divisor is zero.");
}
