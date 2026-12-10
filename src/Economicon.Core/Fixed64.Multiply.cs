// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;

namespace Economicon.Core;

public readonly partial struct Fixed64
{
    // Half a step of the result, in the 2⁻⁶⁴ steps the 128-bit product counts in.
    private const ulong HalfAStepOfTheResult = 1UL << 31;

    /// <summary>
    /// The product, rounded to the nearest step, a product exactly midway between two steps going to the
    /// even one.
    /// </summary>
    /// <exception cref="OverflowException">
    /// The rounded product is outside the range a <see cref="Fixed64"/> holds.
    /// </exception>
    // The JIT refuses this at its default budget, and the call costs more than the arithmetic: a million
    // multiply-and-adds a tick go from 4.998 ms to 1.419 ms once this and the add are inlined
    // (work/m1-fixed-math/progress.md, T3). The throw lives in its own method, so only the hot path inlines.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Fixed64 operator *(Fixed64 left, Fixed64 right)
    {
        if (!TryMultiply(left, right, out var product))
        {
            ThrowOverflow("multiply");
        }

        return product;
    }

    /// <summary>
    /// The multiply for a caller that may not throw: false, and a product of zero, where the operator throws.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryMultiply(Fixed64 left, Fixed64 right, out Fixed64 product)
    {
        var (high, low) = WidenedProduct(left.Raw, right.Raw);

        // Half a step added before the shift turns the shift's floor into rounding half up, for a tenth of
        // what testing the discarded bits costs: that test splits half and half and is mispredicted on every
        // other product, while the fixup below is reached by one product in 2³² and predicted not-taken
        // (work/m1-fixed-math/progress.md, T1).
        var rounded = low + HalfAStepOfTheResult;
        if (rounded < low)
        {
            high++;
        }

        if (high != (int)high)
        {
            product = Zero;
            return false;
        }

        var raw = (high << 32) | (long)(rounded >> 32);

        // The add carried the discarded bits to exactly zero, so the product was exactly midway and the add
        // gave the upper of the two steps. Half to even wants the even one, so an odd result steps down.
        // MinValue is even, so this never leaves the range.
        if ((uint)rounded == 0 && (raw & 1) != 0)
        {
            raw--;
        }

        product = FromRaw(raw);
        return true;
    }

    // The full 128-bit product of two raw values, as its high and low halves. A Q32.32 product carries 64
    // fraction bits, so the 128 bits are always needed before the shift that brings it back to 32.
    private static (long High, ulong Low) WidenedProduct(long left, long right)
    {
        // The unsigned 64x64 product of the two bit patterns, then the two corrections that make it signed:
        // subtract the other operand from the high half once for each negative operand. That is what
        // Math.BigMul(long, long, out long) does, written out because System.Math is banned in tier L, and
        // UInt128's own multiply reaches the same single widening instruction on x64 and ARM64
        // (work/m1-fixed-math/progress.md, T1).
        var product = (UInt128)(ulong)left * (ulong)right;
        var high = unchecked((long)(ulong)(product >> 64) - ((left >> 63) & right) - ((right >> 63) & left));

        return (high, (ulong)product);
    }
}
