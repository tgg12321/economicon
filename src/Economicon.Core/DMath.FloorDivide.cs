// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Economicon.Core;

// Division that rounds the quotient down, towards minus infinity: Python 3's and Lua 5.3's '//', which the rules
// write for whole-number division (work/m3-rules-compile/questions.md, A5). C#'s own '/' on longs rounds
// towards zero instead, so -7 / 2 is -3 there and -4 here.
public static partial class DMath
{
    /// <summary>
    /// The quotient of two counts rounded down, towards minus infinity: 7 and 2 give 3, -7 and 2 give -4.
    /// </summary>
    /// <exception cref="DivideByZeroException"><paramref name="right"/> is zero.</exception>
    /// <exception cref="OverflowException">
    /// <paramref name="left"/> is <see cref="long.MinValue"/> and <paramref name="right"/> is -1, whose quotient
    /// is outside the range a <see cref="long"/> holds.
    /// </exception>
    public static long FloorDivide(long left, long right)
    {
        if (!TryFloorDivide(left, right, out var quotient))
        {
            ThrowFloorDivideFailed(right, "long");
        }

        return quotient;
    }

    /// <summary>
    /// <see cref="FloorDivide(long, long)"/> for a caller that may not throw: false, and a quotient of zero,
    /// where that one throws. A zero <paramref name="right"/> is the divide by zero; the other failure is the
    /// quotient outside the range.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryFloorDivide(long left, long right, out long quotient)
    {
        // C#'s '/' throws for both, and neither is a quotient a long holds.
        if (right == 0 || (left == long.MinValue && right == -1))
        {
            quotient = 0;
            return false;
        }

        // C#'s quotient is truncated towards zero, which is the floor except where something was dropped from
        // a negative quotient: then the floor is one lower. The quotient is negative exactly when the two signs
        // differ, and a remainder takes the left value's sign, so it differs from the right's then too.
        var truncated = left / right;
        var dropped = left - (truncated * right);
        quotient = dropped != 0 && (dropped ^ right) < 0 ? truncated - 1 : truncated;
        return true;
    }

    /// <summary>
    /// The whole number at or below the exact quotient of two values: 7.5 and 2 give 3, -7.5 and 2 give -4.
    /// The floor of the exact quotient, never of the quotient rounded to a step first.
    /// </summary>
    /// <exception cref="DivideByZeroException"><paramref name="right"/> is <see cref="Fixed64.Zero"/>.</exception>
    /// <exception cref="OverflowException">
    /// The whole quotient is outside the range a <see cref="Fixed64"/> holds.
    /// </exception>
    public static Fixed64 FloorDivide(Fixed64 left, Fixed64 right)
    {
        if (!TryFloorDivide(left, right, out var quotient))
        {
            ThrowFloorDivideFailed(right.Raw, "Fixed64");
        }

        return quotient;
    }

    /// <summary>
    /// <see cref="FloorDivide(Fixed64, Fixed64)"/> for a caller that may not throw: false, and a quotient of
    /// zero, where that one throws. A zero <paramref name="right"/> is the divide by zero; any other failure is
    /// a quotient outside the range.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryFloorDivide(Fixed64 left, Fixed64 right, out Fixed64 quotient)
    {
        // Both values count steps of the same size, so the quotient of their steps is their own exact quotient
        // and its floor is one long division, with no rounding before it.
        if (!TryFloorDivide(left.Raw, right.Raw, out var whole) || whole < int.MinValue || whole > int.MaxValue)
        {
            quotient = Fixed64.Zero;
            return false;
        }

        quotient = Fixed64.FromRaw(whole << FractionBits);
        return true;
    }

    // The divisor says which of the two ways it failed, as Fixed64's divide does.
    [DoesNotReturn]
    private static void ThrowFloorDivideFailed(long divisor, string type)
    {
        if (divisor == 0)
        {
            throw new DivideByZeroException($"DMath FloorDivide of {type}: the divisor is zero.");
        }

        throw new OverflowException(
            $"DMath FloorDivide of {type} overflowed: the quotient is outside the range a {type} holds.");
    }
}
