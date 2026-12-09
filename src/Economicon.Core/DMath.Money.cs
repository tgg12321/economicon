// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Economicon.Core;

// The arithmetic for the counts and the money a simulation holds: longs of units and of minor units, because
// Q32.32 holds only about ±2.1 billion and an empire's output or a treasury is far past that (design
// section 5). A long's own + - * wrap silently, and turning on checked arithmetic for every long in tier L is
// not this goal's to do (goal.md, Out), so these four check their own result and throw naming themselves.
public static partial class DMath
{
    /// <summary>The exact sum of two counts or amounts.</summary>
    /// <exception cref="OverflowException">The sum is outside the range a <see cref="long"/> holds.</exception>
    public static long Add(long left, long right)
    {
        if (!TryAdd(left, right, out var sum))
        {
            ThrowMoneyOverflowed("Add", "exact sum");
        }

        return sum;
    }

    /// <summary>
    /// <see cref="Add"/> for a caller that may not throw: false, and a sum of zero, where that one throws.
    /// </summary>
    // The Try forms are marked for inlining so the form that throws, built on each, stays the few
    // instructions it was, and a loop over one has no call per element.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryAdd(long left, long right, out long sum)
    {
        // Two values of the same sign whose sum takes the other sign is the only way an add leaves the range,
        // and the sign bit of (left ^ sum) & (right ^ sum) says exactly that, in three instructions
        // (work/m1-fixed-math/progress.md, T1). The same check Fixed64's add makes, over units rather than
        // 2⁻³² steps.
        var wrapped = unchecked(left + right);
        if (((left ^ wrapped) & (right ^ wrapped)) < 0)
        {
            sum = 0;
            return false;
        }

        sum = wrapped;
        return true;
    }

    /// <summary>The exact difference of two counts or amounts.</summary>
    /// <exception cref="OverflowException">
    /// The difference is outside the range a <see cref="long"/> holds.
    /// </exception>
    public static long Subtract(long left, long right)
    {
        if (!TrySubtract(left, right, out var difference))
        {
            ThrowMoneyOverflowed("Subtract", "exact difference");
        }

        return difference;
    }

    /// <summary>
    /// <see cref="Subtract"/> for a caller that may not throw: false, and a difference of zero, where that
    /// one throws.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TrySubtract(long left, long right, out long difference)
    {
        // The mirror of the add: only two values of opposite sign can leave the range, and then the difference
        // takes the sign of the right one, so it differs from the left one in its sign bit.
        var wrapped = unchecked(left - right);
        if (((left ^ right) & (left ^ wrapped)) < 0)
        {
            difference = 0;
            return false;
        }

        difference = wrapped;
        return true;
    }

    /// <summary>
    /// The exact product of two counts or amounts - a count of units times a price in minor units, say.
    /// </summary>
    /// <exception cref="OverflowException">
    /// The product is outside the range a <see cref="long"/> holds.
    /// </exception>
    public static long Multiply(long left, long right)
    {
        if (!TryMultiply(left, right, out var product))
        {
            ThrowMoneyOverflowed("Multiply", "exact product");
        }

        return product;
    }

    /// <summary>
    /// <see cref="Multiply"/> for a caller that may not throw: false, and a product of zero, where that one
    /// throws.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryMultiply(long left, long right, out long product)
    {
        // The full product in 128 bits, then one comparison: a product fits in a long exactly when
        // truncating it to 64 bits changed nothing. Written over Int128 rather than as the usual
        // divide-the-product-back test, which costs a 64-bit division and still needs the lowest value and -1
        // handled on their own.
        var exact = (Int128)left * right;
        var truncated = unchecked((long)exact);
        if (exact != truncated)
        {
            product = 0;
            return false;
        }

        product = truncated;
        return true;
    }

    /// <summary>
    /// <paramref name="amount"/> scaled by <paramref name="rate"/> - a tax on a treasury, a price times a
    /// count - as a whole number of units again, rounded to the nearest, one exactly midway going to the even
    /// neighbour.
    /// </summary>
    /// <exception cref="OverflowException">
    /// The rounded product is outside the range a <see cref="long"/> holds.
    /// </exception>
    public static long Scale(long amount, Fixed64 rate)
    {
        // Units times the rate's 2⁻³² steps is a product in 2⁻³² steps, up to 127 bits of it, so the 128 bits
        // are needed before the shift that brings it back to whole units.
        var product = (Int128)amount * rate.Raw;

        // Half a unit added before the shift turns the shift's floor into rounding half up, as Fixed64's
        // multiply does it (work/m1-fixed-math/progress.md, T1) and deliberately not as the Int128 reference
        // the tests check this against does.
        var biased = product + HalfAWholeNumber;
        var scaled = biased >> FractionBits;

        // The add carried the discarded steps to exactly zero, so the product was exactly midway and the add
        // gave the upper of the two units. Half to even wants the even one, so an odd result steps down.
        if ((biased & FractionMask) == 0 && !Int128.IsEvenInteger(scaled))
        {
            scaled--;
        }

        var rounded = unchecked((long)scaled);
        if (scaled != rounded)
        {
            ThrowMoneyOverflowed("Scale", "rounded product of the amount and the rate");
        }

        return rounded;
    }

    // The operation and what it could not hold are passed in: an overflow inside a sim tick has to say which
    // helper could not hold its result, and these four differ only in those two words.
    [DoesNotReturn]
    private static void ThrowMoneyOverflowed(string operation, string result) =>
        throw new OverflowException(
            $"DMath {operation} overflowed: the {result} is outside the range a long holds.");
}
