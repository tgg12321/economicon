// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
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
    /// The numbers <paramref name="system"/> draws for <paramref name="entity"/> on tick
    /// <paramref name="tick"/> of the world seeded <paramref name="seed"/>. The ID enters the key as the
    /// 64-bit number its slot and reuse counter make, so the entity that takes a slot over draws its own
    /// numbers and not the ones the entity before it drew.
    /// </summary>
    public static RandomSource ForEntity(WorldSeed seed, NamespacedId system, EntityId entity, long tick) =>
        ForEntity(seed, system, unchecked((long)entity.Bits), tick);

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

    /// <summary>
    /// The stream's next number at least <paramref name="minimum"/> and below <paramref name="maximum"/>,
    /// every value in that span as likely as every other.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="maximum"/> is not above <paramref name="minimum"/>, so no number lies in the span.
    /// </exception>
    public long NextLong(long minimum, long maximum)
    {
        if (maximum <= minimum)
        {
            ThrowSpanHoldsNoNumber(nameof(maximum), maximum);
        }

        // The span as an unsigned width, and the chosen number put back on top of the minimum. Both wrap, and
        // here the wrap is the arithmetic rather than a quantity overflowing: the whole span a long holds is
        // 2^64 - 1 wide, which only an unsigned 64-bit number says, and the two bit patterns subtract and add
        // back exactly modulo 2^64.
        unchecked
        {
            var width = (ulong)maximum - (ulong)minimum;
            return (long)((ulong)minimum + Below(width));
        }
    }

    /// <summary>
    /// The stream's next fraction: at least zero and below one, one of the 2³² steps of 2⁻³² that fit under
    /// one, each step as likely as every other.
    /// </summary>
    public Fixed64 NextFraction() =>
        // A Fixed64 counts steps of 2^-32, so the fraction is a word's worth of steps - and exactly 32 bits of
        // word fill the span [0, 1) with no value left over and nothing to reject. The top half of the word is
        // the half to take: Vigna's shootout turns a word into a real the same way, by shifting the unwanted
        // bits off the bottom, because a generator's lowest bits are the ones that carry weak linear
        // complexity, and "certainly has no impact at all if you generate floating-point numbers using the
        // upper bits" (https://prng.di.unimi.it/, Floating-Point Generators). squares64 is not of that family,
        // but taking the top half costs nothing and the fingerprint freezes the choice either way
        // (work/m1-rng-ids/progress.md, T7). The shifted word is below 2^32, so the cast cannot lose a bit.
        Fixed64.FromRaw((long)(NextBits() >> 32));

    // Lemire's nearly divisionless bounded draw (arXiv:1805.10941, algorithm 5): the word times the width is
    // a 128-bit product whose high half is already a number in the span, each value of it standing for a
    // block of 2^64 words. The first (2^64 mod width) words of every block hand their value one preimage more
    // than the rest, so refusing those - and only those - leaves every value with floor(2^64 / width) words
    // and so the same chance. Chosen in T6 over the bitmask-and-reject and OpenBSD's twice-modulo methods:
    // faster at every width measured, and it takes exactly one word of the stream for every span a game asks
    // for, so a system's position in its stream does not depend on the values it drew
    // (work/m1-rng-ids/progress.md, T6).
    private ulong Below(ulong width)
    {
        var product = (UInt128)NextBits() * width;
        var low = (ulong)product;

        // The division is the one the method is named for: only a word below the width can be one of the
        // refused ones, which for any span under about 2^62 never happens. The threshold is 2^64 mod width,
        // written as the paper's own (-width) % width so a reader can match it to the listing: zero minus the
        // width wraps to 2^64 - width, which reduced by the width again is 2^64 mod width. An off-by-one here
        // would leave exactly one value in 2^64 more likely than the rest, which no test can reach, so this
        // line is held by the paper's listing and by the second implementation that pins the known answers
        // (work/m1-rng-ids/progress.md, T6).
        if (low < width)
        {
            var refusedBelow = unchecked(0UL - width) % width;
            while (low < refusedBelow)
            {
                product = (UInt128)NextBits() * width;
                low = (ulong)product;
            }
        }

        return (ulong)(product >> 64);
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

    // The parameter name is passed in rather than written here, as DMath's guards do it: CA2208 and MA0015
    // require the name an ArgumentOutOfRangeException carries to be a parameter of the method that throws it.
    [DoesNotReturn]
    private static void ThrowSpanHoldsNoNumber(string parameter, long maximum) =>
        throw new ArgumentOutOfRangeException(
            parameter,
            maximum,
            "RandomSource NextLong draws from a span that holds at least one number: the maximum is not "
            + "above the minimum, so there is nothing to draw.");
}
