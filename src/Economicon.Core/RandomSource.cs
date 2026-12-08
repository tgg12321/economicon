// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Economicon.Core;

/// <summary>
/// The random numbers one system draws for one entity, or for one chunk, on one tick - design section 4.5's
/// stream, named a source because the framework reserves the <c>Stream</c> suffix for byte streams. Nothing is
/// shared and nothing is stored in the world: a draw is computed from the world's seed, the system's identity,
/// the entity or chunk number, the tick and the draw's number within the stream, so the same draw comes out
/// whichever thread makes it, in whatever order, on whatever machine.
/// </summary>
/// <remarks>
/// A source is a value that advances as it is drawn from, so each entity's loop keeps its own on the stack.
/// Copying one copies its position: two copies then walk the same numbers.
/// </remarks>
public struct RandomSource
{
    // "Nothing up my sleeve" constants: the SHA-512 initial hash values, which are the fractional parts of the
    // square roots of the first primes, so none of them is a number anyone chose. The four weights are odd, so
    // each part of the key moves the counter on a lattice of its own and no part can be lost. sqrt(2)'s value
    // is even, so the weight is that value plus one. (work/m1-rng-ids/progress.md, T1.)
    private const ulong SeedWeight = 0x6A09_E667_F3BC_C909UL;
    private const ulong SystemWeight = 0xBB67_AE85_84CA_A73BUL;
    private const ulong LaneWeight = 0x3C6E_F372_FE94_F82BUL;
    private const ulong TickWeight = 0xA54F_F53A_5F1D_36F1UL;

    // What keeps an entity's stream and a chunk's stream apart when both carry the same number.
    private const ulong EntitySalt = 0x510E_527F_ADE6_82D1UL;
    private const ulong ChunkSalt = 0x9B05_688C_2B3E_6C1FUL;

    // A squares key: its upper eight hex digits are all different, its lower eight are all different, and it is
    // odd (Widynski, arXiv:2004.06278, section 3).
    private const ulong SquaresKey = 0x548C_9DEB_2F6A_3701UL;

    // The stream's key and its draw number in one number: the key folded, then one more for each draw taken.
    private ulong _counter;

    private RandomSource(ulong counter) => _counter = counter;

    /// <summary>
    /// The numbers <paramref name="system"/> draws for the entity numbered <paramref name="entity"/> on tick
    /// <paramref name="tick"/> of the world seeded <paramref name="seed"/>.
    /// </summary>
    public static RandomSource ForEntity(WorldSeed seed, NamespacedId system, long entity, long tick) =>
        new(Fold(seed, system, entity, tick, EntitySalt));

    /// <summary>
    /// The numbers <paramref name="system"/> draws for the chunk numbered <paramref name="chunk"/> on tick
    /// <paramref name="tick"/> of the world seeded <paramref name="seed"/>. A chunk is a fixed slice of a job's
    /// work, so a chunk's draws are the same however many threads the job ran on.
    /// </summary>
    public static RandomSource ForChunk(WorldSeed seed, NamespacedId system, long chunk, long tick) =>
        new(Fold(seed, system, chunk, tick, ChunkSalt));

    /// <summary>The stream's next 64 random bits.</summary>
    public ulong NextBits()
    {
        // Mixing modulo 2^64: here the wrap is the arithmetic, not a quantity that could overflow. The lane
        // weight is about 2^62, so a source would have to be drawn from that many times before its counter
        // reached the one the next entity's source starts at.
        unchecked
        {
            return Squares(_counter++);
        }
    }

    // Every part of the key times a weight of its own, plus the salt that says which kind of lane it is. The
    // result is 64 bits wide, which is what the draw is: a true random function of the parts would collide at
    // the same rate. What a weighted sum rules out is *structured* collisions, which need two parts to differ
    // by about 2^64 - entity and tick numbers never come within 2^24 of that (progress.md, T1).
    private static ulong Fold(WorldSeed seed, NamespacedId system, long lane, long tick, ulong kindSalt)
    {
        unchecked
        {
            return (seed.Value * SeedWeight)
                + (system.Key * SystemWeight)
                + ((ulong)lane * LaneWeight)
                + ((ulong)tick * TickWeight)
                + kindSalt;
        }
    }

    // squares64: Widynski's counter-based middle-square, five rounds, transcribed from the C listing in
    // arXiv:2004.06278 section 5. The paper's (x >> 32) | (x << 32) is a 32-bit rotation. Chosen in T1 over
    // Philox-4x64 and two keyless mixers on speed and on its published test record for the way a game walks a
    // counter: strided subsets of the counter space, increments other than one, and the counter held still
    // while the key moves.
    private static ulong Squares(ulong counter)
    {
        unchecked
        {
            var x = counter * SquaresKey;
            var y = x;
            var z = y + SquaresKey;

            x = (x * x) + y;
            x = BitOperations.RotateLeft(x, 32);
            x = (x * x) + z;
            x = BitOperations.RotateLeft(x, 32);
            x = (x * x) + y;
            x = BitOperations.RotateLeft(x, 32);

            var fourthRound = (x * x) + z;
            x = BitOperations.RotateLeft(fourthRound, 32);
            return fourthRound ^ (((x * x) + y) >> 32);
        }
    }
}
