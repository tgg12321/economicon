// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The fixed inputs every row of the hash trail is taken over: the recipe
/// <c>Fixed64FingerprintTests</c> generates its million inputs from, so the trail and the fingerprints
/// already recorded cover the same spread (progress.md, T1). Integer multiply, xor and shift only, so the
/// words are the same on every machine, and every input is a pure function of its counter, so a prefix of the
/// set needs no replay and the fast tier can take one.
/// </summary>
internal static class TrailInputs
{
    // 2^32 steps to the whole number, as the fingerprint tests restate it: the shapes below need it to put a
    // value near one.
    private const long RawOne = 1L << 32;

    // The pairs take four words an input over the million inputs that test generates, and the bounds start
    // past them. Restated from there rather than from this trail's own input count, so the trail's inputs are
    // the first of exactly the same set however many rows it takes.
    private const ulong WordsOfThePairStream = 1_000_000 * 4UL;

    // The bound stream takes two words an input over the same million inputs, and the script's words start
    // past them, so no word of the set serves two purposes.
    private const ulong WordsOfTheBoundStream = 1_000_000 * 2UL;

    private const ulong ScriptWordsFrom = WordsOfThePairStream + WordsOfTheBoundStream;

    // Both ends of the range and one step inside each, zero and a step either side, a half in both signs, one
    // and a step either side in both signs, and 2^30 and 2^62 as whole numbers. The generator draws from
    // these so the corners every operation gets wrong appear in the set rather than being left to chance.
    private static readonly long[] Edges =
    [
        long.MinValue,
        long.MinValue + 1,
        long.MaxValue,
        long.MaxValue - 1,
        0,
        1,
        -1,
        1L << 31,
        -(1L << 31),
        RawOne,
        -RawOne,
        RawOne + 1,
        RawOne - 1,
        -(RawOne + 1),
        -(RawOne - 1),
        1L << 62,
    ];

    /// <summary>
    /// The pair of values input <paramref name="index"/> gives an operation: four words, a shape and its
    /// payload for each side, so the shape decides nothing about the value it shapes.
    /// </summary>
    public static (long Left, long Right) PairAt(int index)
    {
        var counter = (ulong)index * 4;

        return (Shaped(Mixed(counter), Mixed(counter + 1)), Shaped(Mixed(counter + 2), Mixed(counter + 3)));
    }

    /// <summary>
    /// The third value input <paramref name="index"/> gives the operations that take three, shaped exactly as
    /// a side of a pair is, so about half the inputs cross the bounds a clamp is given.
    /// </summary>
    public static long BoundAt(int index)
    {
        var counter = WordsOfThePairStream + ((ulong)index * 2);

        return Shaped(Mixed(counter), Mixed(counter + 1));
    }

    /// <summary>
    /// The two words step <paramref name="index"/> of the allocator's script takes: one to choose the action,
    /// one to choose which live ID goes.
    /// </summary>
    public static (ulong Action, ulong Which) StepAt(int index)
    {
        var counter = ScriptWordsFrom + ((ulong)index * 2);

        return (Mixed(counter), Mixed(counter + 1));
    }

    /// <summary>
    /// One raw value, in the shape <paramref name="shape"/> asks for and from the bits of
    /// <paramref name="payload"/>: an edge, a value around zero, a value around one, or any magnitude at all.
    /// Every shape but the edges yields a distance from zero and takes its sign from one bit, so the set
    /// covers both signs of each shape evenly.
    /// </summary>
    private static long Shaped(ulong shape, ulong payload)
    {
        if ((shape & 3) == 0)
        {
            return Edges[(shape >> 9) & 15];
        }

        var magnitude = (shape & 3) switch
        {
            // A fraction below 2^-15: the values around zero, where the last steps are all there is.
            1 => payload & 0x1_FFFF,
            // Within 2^-17 of one, where a rate or a ratio usually sits.
            2 => (RawOne - 0x8000) + (payload & 0xFFFF),
            // Every magnitude the range holds, from one step to the highest value: the payload shifted down
            // by a shift the shape picks, so each power of two gets about as many values as every other.
            _ => (payload >> (int)((shape >> 2) & 63)) & long.MaxValue,
        };

        return (shape & 0x100) != 0 ? -(long)magnitude : (long)magnitude;
    }

    /// <summary>
    /// SplitMix64's mixing rounds over the golden-ratio stride times <paramref name="counter"/>: Vigna's
    /// reference splitmix64.c (https://prng.di.unimi.it/splitmix64.c), as the fingerprint tests use it.
    /// </summary>
    private static ulong Mixed(ulong counter)
    {
        // Mixing modulo 2^64: here the wrap is the arithmetic, not a quantity that could overflow.
        unchecked
        {
            var word = counter * 0x9E37_79B9_7F4A_7C15UL;
            word = (word ^ (word >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
            word = (word ^ (word >> 27)) * 0x94D0_49BB_1331_11EBUL;

            return word ^ (word >> 31);
        }
    }
}
