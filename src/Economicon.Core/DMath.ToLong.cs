// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

public static partial class DMath
{
    // 2^32 steps to the whole number, so the fraction a value carries is its low 32 bits and half a step is
    // the highest of them.
    private const int FractionBits = 32;

    private const long FractionMask = (1L << FractionBits) - 1;

    private const long HalfAWholeNumber = 1L << (FractionBits - 1);

    /// <summary>The whole number at or below <paramref name="value"/>.</summary>
    // None of the four can overflow: Q32.32 leaves 32 bits for the whole number, so every result lies
    // between -2³¹ and 2³¹, both of which a long holds with 32 bits to spare. Ceiling and Round of
    // Fixed64.MaxValue give 2³¹, one above the highest whole number a Fixed64 itself holds, which is why
    // these return a long rather than a Fixed64 and why none of them needs a range check.
    public static long Floor(Fixed64 value) => value.Raw >> FractionBits;

    /// <summary>The whole number at or above <paramref name="value"/>.</summary>
    public static long Ceiling(Fixed64 value)
    {
        // Floor, then a step up when anything was dropped. Negating and flooring instead would have to negate
        // Fixed64.MinValue, whose distance from zero the type does not hold.
        var floor = Floor(value);

        return (value.Raw & FractionMask) == 0 ? floor : floor + 1;
    }

    /// <summary><paramref name="value"/> with its fraction dropped, which moves it towards zero.</summary>
    // Integer division truncates towards zero by definition, and dividing by a power of two is the shift the
    // floor above takes plus the one fixup for a negative value, which the compiler writes out itself.
    public static long Truncate(Fixed64 value) => value.Raw / (1L << FractionBits);

    /// <summary>
    /// The whole number nearest <paramref name="value"/>, one exactly midway between two going to the even
    /// one.
    /// </summary>
    public static long Round(Fixed64 value)
    {
        var floor = Floor(value);
        var fraction = value.Raw & FractionMask;

        if (fraction != HalfAWholeNumber)
        {
            // The fraction is measured up from the floor and is never negative, so one comparison decides
            // both signs: below a half the floor is nearer, above it the next whole number is.
            return fraction < HalfAWholeNumber ? floor : floor + 1;
        }

        // Exactly midway, so the two neighbours are equally near and the goal's rule picks the even one
        // (goal.md, Decisions already made). An odd floor means the number above it is the even neighbour.
        return (floor & 1) == 0 ? floor : floor + 1;
    }
}
