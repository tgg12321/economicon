// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Economicon.Core;

/// <summary>
/// The engine's math for the numbers a simulation holds: <see cref="long"/> counts and money, and
/// <see cref="Fixed64"/> prices, rates and ratios. Every result is the same bits on every machine, and one
/// that does not fit throws instead of wrapping. <c>System.Math</c> is banned in simulation assemblies;
/// this is what they use instead.
/// </summary>
public static partial class DMath
{
    // 2^32 steps to the whole number: Q32.32's one scale, which the conversions out to a long read as the
    // fraction a value carries (its low 32 bits, half a whole number being the highest of them) and the money
    // helpers read as the steps a rate measures in.
    private const int FractionBits = 32;

    private const long FractionMask = (1L << FractionBits) - 1;

    private const long HalfAWholeNumber = 1L << (FractionBits - 1);

    /// <summary>The distance of <paramref name="value"/> from zero.</summary>
    /// <exception cref="OverflowException">
    /// <paramref name="value"/> is <see cref="long.MinValue"/>, whose distance from zero is outside the range
    /// a <see cref="long"/> holds.
    /// </exception>
    public static long Abs(long value)
    {
        // Two's complement holds one more negative value than positive, so the lowest value's distance from
        // zero is the one distance the type cannot hold. Tested here rather than left to a checked context, so
        // Debug and Release fail the same way and the message can name the function
        // (work/m1-fixed-math/questions.md, A5).
        if (value == long.MinValue)
        {
            ThrowAbsOverflowed("long");
        }

        return value < 0 ? -value : value;
    }

    /// <summary>The distance of <paramref name="value"/> from zero.</summary>
    /// <exception cref="OverflowException">
    /// <paramref name="value"/> is <see cref="Fixed64.MinValue"/>, whose distance from zero is outside the
    /// range a <see cref="Fixed64"/> holds.
    /// </exception>
    public static Fixed64 Abs(Fixed64 value)
    {
        if (value.Raw == long.MinValue)
        {
            ThrowAbsOverflowed("Fixed64");
        }

        // The negation is taken on the raw steps rather than through the negate operator, whose own range
        // check would then name negate in a message the caller's Abs raised.
        return Fixed64.FromRaw(value.Raw < 0 ? -value.Raw : value.Raw);
    }

    /// <summary>-1 for a negative <paramref name="value"/>, 0 for zero, and 1 for a positive one.</summary>
    public static int Sign(long value)
    {
        if (value < 0)
        {
            return -1;
        }

        return value > 0 ? 1 : 0;
    }

    /// <summary>-1 for a negative <paramref name="value"/>, 0 for zero, and 1 for a positive one.</summary>
    // Q32.32 puts the point in a fixed place, so a value's sign is the sign of its raw count of steps.
    public static int Sign(Fixed64 value) => Sign(value.Raw);

    /// <summary>The lower of <paramref name="left"/> and <paramref name="right"/>.</summary>
    public static long Min(long left, long right) => left < right ? left : right;

    /// <summary>The lower of <paramref name="left"/> and <paramref name="right"/>.</summary>
    public static Fixed64 Min(Fixed64 left, Fixed64 right) => left < right ? left : right;

    /// <summary>The higher of <paramref name="left"/> and <paramref name="right"/>.</summary>
    public static long Max(long left, long right) => left > right ? left : right;

    /// <summary>The higher of <paramref name="left"/> and <paramref name="right"/>.</summary>
    public static Fixed64 Max(Fixed64 left, Fixed64 right) => left > right ? left : right;

    /// <summary>
    /// <paramref name="value"/> brought inside <paramref name="minimum"/> and <paramref name="maximum"/>,
    /// which are both included.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="minimum"/> is above <paramref name="maximum"/>.
    /// </exception>
    public static long Clamp(long value, long minimum, long maximum)
    {
        // Compared, not subtracted: bounds a whole range apart would overflow a difference and let the call
        // through with no value to return.
        if (minimum > maximum)
        {
            ThrowClampBoundsCrossed(nameof(minimum), "long");
        }

        if (value < minimum)
        {
            return minimum;
        }

        return value > maximum ? maximum : value;
    }

    /// <summary>
    /// <paramref name="value"/> brought inside <paramref name="minimum"/> and <paramref name="maximum"/>,
    /// which are both included.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="minimum"/> is above <paramref name="maximum"/>.
    /// </exception>
    public static Fixed64 Clamp(Fixed64 value, Fixed64 minimum, Fixed64 maximum)
    {
        if (minimum > maximum)
        {
            ThrowClampBoundsCrossed(nameof(minimum), "Fixed64");
        }

        if (value < minimum)
        {
            return minimum;
        }

        return value > maximum ? maximum : value;
    }

    [DoesNotReturn]
    private static void ThrowAbsOverflowed(string type) =>
        throw new OverflowException(
            $"DMath Abs of {type} overflowed: the lowest value's distance from zero is outside the range a "
            + $"{type} holds.");

    // The parameter name is passed in rather than written here: CA2208 and MA0015 both require the name a
    // ArgumentOutOfRangeException carries to be a parameter of the method that throws it, and a literal in
    // this helper names a parameter it does not have.
    [DoesNotReturn]
    private static void ThrowClampBoundsCrossed(string parameter, string type) =>
        throw new ArgumentOutOfRangeException(
            parameter,
            $"DMath Clamp of {type}: the minimum is above the maximum, so no value lies between them.");
}
