// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Tests;

/// <summary>
/// The grids the field-image checks are taken over, built the same way for the cross-machine fingerprint and
/// for the golden pictures so the two can never drift apart. Every value is a function of integers alone, so
/// the same grid comes out on every machine and any one of its cells can be worked out without replaying the
/// cells before it.
/// </summary>
internal static class FieldGrids
{
    /// <summary>
    /// Six distinct values spanning 0 to 8, so each falls on a stop exactly and the highest lands in the
    /// top-left corner and the lowest in the bottom-right. Shared with <see cref="FieldRasterizerTests"/>,
    /// where the 3 x 2 picture it draws is pinned byte by byte.
    /// </summary>
    internal static long[] Orientation => [8, 1, 2, 3, 4, 0];

    /// <summary>A value on each of the nine stops: nine cells spanning 0 to 8 in order.</summary>
    internal static long[] EveryStop => [0, 1, 2, 3, 4, 5, 6, 7, 8];

    /// <summary>
    /// The corners of the whole-number range, which is where the mapping's arithmetic can overflow: both
    /// ends, a step inside each, zero and a step either side, and both signs of 2⁶².
    /// </summary>
    internal static long[] WholeRange =>
    [
        long.MinValue,
        long.MinValue + 1,
        -1,
        0,
        1,
        1L << 62,
        -(1L << 62),
        long.MaxValue - 1,
        long.MaxValue,
    ];

    /// <summary>
    /// The square of the distance from the grid's centre, so the picture is a bowl: a smooth field whose
    /// colours depend on the value alone and not on where the cell sits, which rings that came out circular
    /// show.
    /// </summary>
    internal static long[] Bowl(int width, int height)
    {
        var values = new long[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                long dx = x - (width / 2);
                long dy = y - (height / 2);
                values[(y * width) + x] = (dx * dx) + (dy * dy);
            }
        }

        return values;
    }

    /// <summary>
    /// A smooth diagonal ramp of <see cref="Fixed64"/> raw counts, rising an eighth of a whole number a cell
    /// to the right and a sixteenth a cell down, so the lowest value is the top-left corner and the highest
    /// the bottom-right.
    /// </summary>
    internal static long[] Diagonal(int width, int height)
    {
        const long eighth = (1L << 32) / 8;
        const long sixteenth = (1L << 32) / 16;

        var raws = new long[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                raws[(y * width) + x] = (x * eighth) + (y * sixteenth);
            }
        }

        return raws;
    }

    /// <summary>
    /// A grid of generated values spread over every magnitude the range holds, taking two mixed words a cell
    /// from a counter stream that starts at <paramref name="counterBase"/>. Each grid in a set gets a base of
    /// its own, so no two grids share a value by accident.
    /// </summary>
    internal static long[] Spread(int width, int height, ulong counterBase)
    {
        var values = new long[width * height];
        for (var index = 0; index < values.Length; index++)
        {
            var counter = counterBase + ((ulong)index * 2);
            values[index] = Shaped(Mixed(counter), Mixed(counter + 1));
        }

        return values;
    }

    /// <summary>
    /// A grid of generated <see cref="Fixed64"/> raw counts within 2⁻¹⁶ of one in both signs, the shape a
    /// rate or a ratio usually has, so a field of them spans a range far narrower than the type's.
    /// </summary>
    internal static long[] AroundOne(int width, int height, ulong counterBase)
    {
        const long rawOne = 1L << 32;

        var raws = new long[width * height];
        for (var index = 0; index < raws.Length; index++)
        {
            var counter = counterBase + ((ulong)index * 2);
            var word = Mixed(counter);
            var magnitude = (rawOne - 0x8000) + (long)(Mixed(counter + 1) & 0xFFFF);
            raws[index] = (word & 1) != 0 ? -magnitude : magnitude;
        }

        return raws;
    }

    /// <summary>A run of <paramref name="count"/> values counting up from <paramref name="first"/>.</summary>
    internal static long[] Run(long first, int count)
    {
        var values = new long[count];
        for (var index = 0; index < count; index++)
        {
            values[index] = first + index;
        }

        return values;
    }

    /// <summary>The same value in every cell of a <paramref name="width"/> x <paramref name="height"/> grid.</summary>
    internal static long[] Flat(int width, int height, long value)
    {
        var values = new long[width * height];
        Array.Fill(values, value);
        return values;
    }

    // One value in the shape the shape word asks for: a corner of the range, or a magnitude the payload's
    // bits give shifted down by a shift the shape picks, so each power of two gets about as many values as
    // every other. The sign comes from a bit of the shape, so both signs of each magnitude appear.
    private static long Shaped(ulong shape, ulong payload)
    {
        if ((shape & 7) == 0)
        {
            return WholeRange[(shape >> 9) % 9];
        }

        var magnitude = (payload >> (int)((shape >> 2) & 63)) & long.MaxValue;

        return (shape & 0x100) != 0 ? -(long)magnitude : (long)magnitude;
    }

    // SplitMix64's mixing rounds over the golden-ratio stride times the counter: Vigna's reference
    // splitmix64.c (https://prng.di.unimi.it/splitmix64.c), as Fixed64FingerprintTests uses it. Integer
    // multiply, xor and shift only, so the word is the same on every machine, and a function of the counter
    // alone, so no state is carried between cells. System.Random is not an option: its sequence is not
    // promised to stay the same between runtimes.
    private static ulong Mixed(ulong counter)
    {
        var word = counter * 0x9E37_79B9_7F4A_7C15UL;
        word = (word ^ (word >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
        word = (word ^ (word >> 27)) * 0x94D0_49BB_1331_11EBUL;

        return word ^ (word >> 31);
    }
}
