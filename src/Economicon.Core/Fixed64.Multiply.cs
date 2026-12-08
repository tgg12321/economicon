// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

public readonly partial struct Fixed64
{
    /// <summary>The product.</summary>
    public static Fixed64 operator *(Fixed64 left, Fixed64 right)
    {
        var (high, low) = WidenedProduct(left.Raw, right.Raw);

        return FromRaw(unchecked((high << 32) | (long)(low >> 32)));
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
