// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Economicon.Core;

// Every operation here is a few instructions behind a call the JIT will not inline on its own, and a sim tick
// runs millions of them, so each one is marked for inlining: the add alone takes a million multiply-and-adds
// from 4.998 ms to 3.479 ms (work/m1-fixed-math/progress.md, T3).
public readonly partial struct Fixed64
{
    /// <summary>The exact sum.</summary>
    /// <exception cref="OverflowException">The sum is outside the range a <see cref="Fixed64"/> holds.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Fixed64 operator +(Fixed64 left, Fixed64 right)
    {
        // Two values of the same sign whose sum takes the other sign is the only way an add leaves the range,
        // and the sign bit of (left ^ sum) & (right ^ sum) says exactly that, in three instructions
        // (work/m1-fixed-math/progress.md, T1). The sum is unchecked and tested here rather than left to a
        // checked context, so Debug and Release fail the same way and the message can name the operation
        // (work/m1-fixed-math/questions.md, A5).
        var sum = unchecked(left.Raw + right.Raw);
        if (((left.Raw ^ sum) & (right.Raw ^ sum)) < 0)
        {
            ThrowOverflow("add");
        }

        return FromRaw(sum);
    }

    /// <summary>The exact difference.</summary>
    /// <exception cref="OverflowException">
    /// The difference is outside the range a <see cref="Fixed64"/> holds.
    /// </exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Fixed64 operator -(Fixed64 left, Fixed64 right)
    {
        // The mirror of the add: only two values of opposite sign can leave the range, and then the difference
        // takes the sign of the right one, so it differs from the left one in its sign bit.
        var difference = unchecked(left.Raw - right.Raw);
        if (((left.Raw ^ right.Raw) & (left.Raw ^ difference)) < 0)
        {
            ThrowOverflow("subtract");
        }

        return FromRaw(difference);
    }

    /// <summary>The exact negation.</summary>
    /// <exception cref="OverflowException">
    /// The value is <see cref="MinValue"/>, whose negation is outside the range a <see cref="Fixed64"/> holds.
    /// </exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Fixed64 operator -(Fixed64 value)
    {
        // Two's complement holds one more negative value than positive, so the lowest value has no negation.
        if (value.Raw == long.MinValue)
        {
            ThrowOverflow("negate");
        }

        return FromRaw(-value.Raw);
    }

    [DoesNotReturn]
    private static void ThrowOverflow(string operation) =>
        throw new OverflowException(
            $"Fixed64 {operation} overflowed: the exact result is outside the range a Fixed64 holds.");
}
