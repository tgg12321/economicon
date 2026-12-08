// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Economicon.Core.Tests;

// The arithmetic the four functions are built from: binary fixed point on BigIntegers, every series summed at
// twice the reference's fraction bits so that its own roundings stay far below the step the result is rounded
// to. Only shifts, multiplications and divisions of exact integers are used, so each step's error is at most
// one step of the working scale and the sum of them is bounded by the term count (MPFR, The MPFR Library:
// Algorithms and Proofs, section 2.1).
internal static partial class AccuracyReference
{
    /// <summary>The largest whole number of 2⁻¹²⁸ steps at or below the square root of <paramref name="value"/>.</summary>
    private static BigInteger IntegerSquareRoot(BigInteger value)
    {
        if (value.IsZero)
        {
            return BigInteger.Zero;
        }

        // Newton's method from an estimate above the root: each step at least halves the error and the
        // sequence decreases, so the first step that does not fall is the floor itself.
        var estimate = BigInteger.One << (int)((value.GetBitLength() / 2) + 1);
        var next = (estimate + (value / estimate)) >> 1;

        while (next < estimate)
        {
            estimate = next;
            next = (estimate + (value / estimate)) >> 1;
        }

        return estimate;
    }
}
