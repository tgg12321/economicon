// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The rows of the trail's random-draw section: every draw kind <c>RandomFingerprintTests</c> folds, taken
/// from an entity's stream and from a chunk's. A draw is a pure function of its key, so the pair the input
/// gives is the key and the draw takes one number from the source it makes.
/// </summary>
public static class RandomRows
{
    // The systems a key names: the two the engine's own scenarios use, the trail's own ID (where
    // RandomFingerprintTests names a mod's system, which no engine file does), and the shortest ID the rule
    // allows, whose key is as short a piece of text as the engine will ever hash. Four of them, so the seed
    // word's top two bits name one exactly.
    private static readonly NamespacedId[] Systems =
    [
        new("engine:rng-draws"),
        new("engine:entity-ids"),
        new("engine:hash-trail"),
        new("a:b"),
    ];

    /// <summary>
    /// Every draw kind on each of the two streams a key can name. The kind and the stream are both in the
    /// row's name: a stream that started salting its key differently would move one row of a pair and leave
    /// the other where it was.
    /// </summary>
    public static TrailRow[] Draws() =>
    [
        .. RowsOf("entity", static (seed, lane, tick) => RandomSource.ForEntity(SeedOf(seed), SystemOf(seed), lane, tick)),
        .. RowsOf("chunk", static (seed, chunk, tick) => RandomSource.ForChunk(SeedOf(seed), SystemOf(seed), chunk, tick)),
    ];

    /// <summary>
    /// One stream's three rows. Every row takes the same three words as its key - the first is the world's
    /// seed and names the system, the second is the entity or chunk number and the third the tick - so a key
    /// that hashed differently on one machine moves all three rows of the stream together.
    /// </summary>
    private static TrailRow[] RowsOf(string stream, Func<long, long, long, RandomSource> source) =>
    [
        new($"{stream}-next-bits", 3, (seed, lane, tick) => TrailRow.Hex(source(seed, lane, tick).NextBits())),

        // The span is the pair itself, so both of its ends are on the line and the span needs no word of its
        // own. About half the pairs name a span whose maximum is not above its minimum, which holds no number
        // to draw: the one failure this draw's contract has, and the trail writes it as the outcome it is.
        new(
            $"{stream}-next-long",
            3,
            (minimum, maximum, tick) =>
                TrailRow.Hex((ulong)source(minimum, maximum, tick).NextLong(minimum, maximum))),

        new(
            $"{stream}-next-fraction",
            3,
            (seed, lane, tick) => TrailRow.Hex((ulong)source(seed, lane, tick).NextFraction().Raw)),
    ];

    private static WorldSeed SeedOf(long word) => new((ulong)word);

    // The seed word's top two bits, which name one of the four systems exactly rather than by a remainder,
    // and which the line carries along with the seed.
    private static NamespacedId SystemOf(long word) => Systems[(ulong)word >> 62];
}
