// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The same-bits check for the random source and the namespaced ID's key: every draw kind taken from a
/// million generated keys, the bits of each result folded into one 64-bit fingerprint per draw kind, and that
/// fingerprint compared with a constant. CI runs this on Windows x64, Linux x64 and macOS ARM64, so a draw
/// that differs by one bit on one machine turns the row for that draw kind red on that machine alone.
/// </summary>
/// <remarks>
/// One fingerprint per piece rather than one over everything (work/m1-rng-ids/questions.md, A3): the
/// allocator's row joins these in T13 without any constant here changing, and a failure names what moved.
/// The constants were computed by a second implementation in another language (tmp/t8/reference.py, recorded
/// in work/m1-rng-ids/progress.md), which folds the same recipe over reference implementations of squares64,
/// Lemire's bounded draw and FNV-1a with Moremur written from their papers, so a row agreeing here is two
/// implementations agreeing rather than this code repeating itself.
/// </remarks>
[Category("Slow")]
public class RandomFingerprintTests
{
    private const int KeyCount = 1_000_000;

    // Ten words a key: a shape and a payload for the seed, the lane and the tick, a shape and two payloads
    // for the span, and one word for the kind of lane and the system. Drawing a shape from its own word keeps
    // it from deciding anything about the value it shapes.
    private const int WordsPerKey = 10;

    // The allocator's script: how many allocate-or-remove steps it takes, how many IDs its world may hold at
    // once, and the two words a step needs - one to choose the action, one to choose which live ID goes. The
    // bound is small on purpose: 256 slots over a million steps hands every slot out thousands of times, so
    // the row is as much about the reuse order as about the first ID of each slot.
    private const int ScriptSteps = 1_000_000;
    private const int ScriptSlotBound = 256;
    private const int WordsPerStep = 2;

    // The script's words continue the generator's stream where the key set ends, so no word of it serves two
    // purposes.
    private const ulong ScriptWordsFrom = (ulong)KeyCount * WordsPerKey;

    // FNV-1a's 64-bit offset basis and prime, as Fixed64FingerprintTests folds with.
    private const ulong OffsetBasis = 0xCBF2_9CE4_8422_2325;
    private const ulong Prime = 0x0000_0100_0000_01B3;

    // The systems a key names: the two the engine's own scenarios use, the test mod's, and the shortest ID
    // the rule allows, whose key is as short a piece of text as the engine will ever hash.
    private static readonly NamespacedId[] Systems =
    [
        new("engine:rng-draws"),
        new("engine:entity-ids"),
        new("testmod:pricing"),
        new("a:b"),
    ];

    // Both ends of the seed and a step inside each: a seed is a 64-bit pattern with no sign, so its edges are
    // 0 and ulong.MaxValue.
    private static readonly ulong[] SeedEdges = [0, ulong.MaxValue, 1, ulong.MaxValue - 1];

    // The edges of a 64-bit number, for an entity number, a chunk index and the low end of a span. The fold
    // takes a lane as a bit pattern, so the negative ends belong in the set even though a world numbers its
    // entities from zero.
    private static readonly long[] LongEdges =
    [
        0,
        1,
        -1,
        2,
        long.MinValue,
        long.MinValue + 1,
        long.MaxValue,
        long.MaxValue - 1,
    ];

    // A tick is counted from zero and never runs backwards, so its edges are the bottom and the top of what a
    // long holds going up.
    private static readonly long[] TickEdges = [0, 1, long.MaxValue, long.MaxValue - 1];

    /// <summary>
    /// The IDs whose 64-bit keys are a row of their own: the names the engine and the test mod already give
    /// parts, two names a character apart, a pack and a name of one character, every character class the rule
    /// allows, and both ways to reach the 128-character limit.
    /// </summary>
    private static readonly string[] Ids =
    [
        "a:b",
        "engine:entity-ids",
        "engine:rng-draws",
        "engine:tick",
        "engine:tock",
        "economicon:diag-load",
        "diag:system0.series0",
        "diag:system9.series9",
        "my_pack-2.0:some.name_1-x",
        "testmod:pricing",
        "0:0",
        new string('z', 64) + ":" + new string('z', 63),
        "pack:" + new string('a', 123),
    ];

    private static IEnumerable<TestCaseData> DrawKinds()
    {
        yield return DrawKind("64 random bits", 0xD82A_4F78_1282_0A83, (source, _, _) => source.NextBits());
        yield return DrawKind(
            "a number in a span",
            0x1071_0C97_078A_8331,
            (source, minimum, maximum) => (ulong)source.NextLong(minimum, maximum));
        yield return DrawKind(
            "a fraction below one",
            0xB2AB_F61C_C8B1_BF5E,
            (source, _, _) => (ulong)source.NextFraction().Raw);
    }

    [TestCaseSource(nameof(DrawKinds))]
    public void Draw_OverAMillionGeneratedKeys_FoldsToItsRecordedFingerprint(
        string kind, ulong expected, Func<RandomSource, long, long, ulong> draw)
    {
        var fingerprint = FingerprintOf(draw);

        Assert.That(
            fingerprint,
            Is.EqualTo(expected),
            FormattableString.Invariant($"RandomSource {kind} folded to 0x{fingerprint:X16}"));
    }

    // The keys are the other half of a draw: a stream is keyed by the system that draws from it, so the number
    // an ID hashes to is part of every result the rows above fold.
    [Test]
    public void Key_OfTheFixedListOfIds_FoldsToItsRecordedFingerprint()
    {
        var fingerprint = OffsetBasis;
        foreach (var text in Ids)
        {
            fingerprint = Folded(fingerprint, new NamespacedId(text).Key);
        }

        Assert.That(
            fingerprint,
            Is.EqualTo(0xD16C_AD33_C310_3829),
            FormattableString.Invariant($"The namespaced IDs' keys folded to 0x{fingerprint:X16}"));
    }

    // The allocator's row: the IDs it hands out over the script below. An ID is a slot and a reuse counter,
    // so this row moves if a slot is handed out in a different order, if a counter is bumped a different
    // number of times, or if a freed slot comes back at a different moment - the three ways the allocator
    // could differ between machines without any single ID looking wrong.
    [Test]
    public void IdsAnAllocatorHandsOut_OverTheFixedScript_FoldToTheirRecordedFingerprint()
    {
        var script = RunTheScript();

        Assert.That(
            script.Fingerprint,
            Is.EqualTo(0x442D_6ECB_AAD2_EA86),
            FormattableString.Invariant($"The allocator's IDs folded to 0x{script.Fingerprint:X16}"));
    }

    // What the row above is worth depends on the script reaching the allocator's interesting states. Without
    // this, a recipe edit that never freed a slot, or never filled the world, would leave the row green over
    // a script that only ever counted upwards.
    [Test]
    public void TheScript_HandsOutEverySlotManyTimesOverAndReachesBothEndsOfTheWorld()
    {
        var script = RunTheScript();

        Assert.Multiple(() =>
        {
            // Measured over this script: all 256 slots, reuse counters to 6,657, 993 steps with the world
            // full and 3,718 with nothing alive, out of 500,090 allocations and 499,910 removals.
            Assert.That(script.HighestSlot, Is.EqualTo(ScriptSlotBound - 1), "every slot the bound allows");
            Assert.That(script.HighestReuse, Is.GreaterThan(1_000), "slots handed out again and again");
            Assert.That(script.StepsWithTheWorldFull, Is.GreaterThan(100), "steps with every ID alive");
            Assert.That(script.StepsWithNothingAlive, Is.GreaterThan(100), "steps with nothing alive");
            Assert.That(script.Allocations, Is.GreaterThan(ScriptSteps / 4), "allocations");
            Assert.That(script.Removals, Is.GreaterThan(ScriptSteps / 4), "removals");
        });
    }

    // Without this the rows above could all pass over a key set that had quietly collapsed - every seed zero,
    // say - and say nothing about any machine. It checks the set is the one the goal asks for: every edge of
    // every part of a key, both kinds of lane and every system.
    [Test]
    public void GeneratedKeys_ReachEveryEdgeOfEveryPartOfAKey()
    {
        var seeds = new HashSet<ulong>();
        var lanes = new HashSet<long>();
        var ticks = new HashSet<long>();
        var kinds = new HashSet<bool>();
        var systems = new HashSet<int>();
        for (var index = 0; index < KeyCount; index++)
        {
            var key = KeyAt(index);
            seeds.Add(key.Seed);
            lanes.Add(key.Lane);
            ticks.Add(key.Tick);
            kinds.Add(key.IsChunk);
            systems.Add(key.System);
        }

        Assert.Multiple(() =>
        {
            Assert.That(SeedEdges.Where(edge => !seeds.Contains(edge)), Is.Empty, "seed edges never generated");
            Assert.That(LongEdges.Where(edge => !lanes.Contains(edge)), Is.Empty, "lane edges never generated");
            Assert.That(TickEdges.Where(edge => !ticks.Contains(edge)), Is.Empty, "tick edges never generated");
            Assert.That(kinds, Has.Count.EqualTo(2), "entity and chunk lanes both generated");
            Assert.That(systems, Has.Count.EqualTo(Systems.Length), "every system named by some key");
        });
    }

    // The span row folds whatever span each key asks for, so what it is worth depends on the spans reaching
    // the cases the range draw treats differently: the span of one value it must return without choosing, the
    // whole span a long holds, the widths whose refusal threshold sends Lemire's method back for another word,
    // and the powers of two it never refuses at all.
    [Test]
    public void GeneratedKeys_ReachTheSpansTheRangeDrawTreatsDifferently()
    {
        var ofOneValue = 0;
        var wholeLongSpan = 0;
        var refusingAQuarterOfWords = 0;
        var aPowerOfTwo = 0;
        for (var index = 0; index < KeyCount; index++)
        {
            var key = KeyAt(index);
            var width = unchecked((ulong)key.Maximum - (ulong)key.Minimum);
            ofOneValue += width == 1 ? 1 : 0;
            wholeLongSpan += key.Minimum == long.MinValue && key.Maximum == long.MaxValue ? 1 : 0;
            refusingAQuarterOfWords += RefusalThreshold(width) >= 1UL << 62 ? 1 : 0;
            aPowerOfTwo += (width & (width - 1)) == 0 ? 1 : 0;
        }

        Assert.Multiple(() =>
        {
            // Measured over this set: 189,801 spans of one value, 3,835 whole-long spans, 78,899 widths that
            // refuse at least a quarter of all words and 348,024 powers of two. Each floor is far under its
            // number and far over an accident, so a recipe edit that left a case reachable by a handful of
            // keys is as wrong as one that lost it.
            Assert.That(ofOneValue, Is.GreaterThan(10_000), "spans of one value");
            Assert.That(wholeLongSpan, Is.GreaterThan(1_000), "the whole span a long holds");
            Assert.That(refusingAQuarterOfWords, Is.GreaterThan(10_000), "widths that send the draw back for another word");
            Assert.That(aPowerOfTwo, Is.GreaterThan(10_000), "widths nothing is ever refused for");
        });
    }

    private static TestCaseData DrawKind(
        string kind, ulong expected, Func<RandomSource, long, long, ulong> draw) =>
        new TestCaseData(kind, expected, draw).SetArgDisplayNames(kind);

    /// <summary>
    /// The fingerprint of one draw kind over the whole key set: one word folded per key, the bits of what the
    /// draw gave. A draw that does not take a span ignores the two it is handed, as the bits draw does.
    /// </summary>
    private static ulong FingerprintOf(Func<RandomSource, long, long, ulong> draw)
    {
        var fingerprint = OffsetBasis;
        for (var index = 0; index < KeyCount; index++)
        {
            var key = KeyAt(index);
            fingerprint = Folded(fingerprint, draw(SourceOf(key), key.Minimum, key.Maximum));
        }

        return fingerprint;
    }

    // FNV-1a's step, taken a 64-bit word at a time rather than a byte at a time. An xor and a multiply by an
    // odd number are both reversible, so two runs that differ in one word can never fold to the same
    // fingerprint, however many words follow.
    private static ulong Folded(ulong fingerprint, ulong word) => unchecked((fingerprint ^ word) * Prime);

    private static RandomSource SourceOf(DrawKey key) =>
        key.IsChunk
            ? RandomSource.ForChunk(new WorldSeed(key.Seed), Systems[key.System], key.Lane, key.Tick)
            : RandomSource.ForEntity(new WorldSeed(key.Seed), Systems[key.System], key.Lane, key.Tick);

    // How many of the 2^64 words Lemire's method refuses for a span this wide: 2^64 mod width, which is zero
    // for a power of two and close to half for a width just over 2^63.
    private static ulong RefusalThreshold(ulong width) => unchecked(0UL - width) % width;

    /// <summary>
    /// The key at <paramref name="index"/> of the set: the fixed recipe the fingerprints are taken over, a
    /// pure function of the index, so any one key can be reproduced without replaying the ones before it.
    /// </summary>
    private static DrawKey KeyAt(int index)
    {
        var counter = (ulong)index * WordsPerKey;
        var (minimum, maximum) = ShapedSpan(Mixed(counter + 6), Mixed(counter + 7), Mixed(counter + 8));
        var pick = Mixed(counter + 9);

        return new DrawKey(
            ShapedSeed(Mixed(counter), Mixed(counter + 1)),
            (int)((pick >> 8) % (ulong)Systems.Length),
            ShapedLane(Mixed(counter + 2), Mixed(counter + 3)),
            ShapedTick(Mixed(counter + 4), Mixed(counter + 5)),
            (pick & 1) != 0,
            minimum,
            maximum);
    }

    // An edge, a seed low enough that its neighbours are in the set too, or any of the 2^64.
    private static ulong ShapedSeed(ulong shape, ulong payload) => (shape & 3) switch
    {
        0 => SeedEdges[(shape >> 8) & 3],
        1 => payload & 0xFFFF,
        _ => payload,
    };

    // An edge, an entity number a world really reaches, its negative - which the fold takes as a bit pattern
    // rather than refusing - or any of the 2^64.
    private static long ShapedLane(ulong shape, ulong payload) => (shape & 3) switch
    {
        0 => LongEdges[(shape >> 8) & 7],
        1 => (long)(payload & 0xFFFF),
        2 => -(long)(payload & 0xFFFF),
        _ => unchecked((long)payload),
    };

    // An edge, a tick a world reaches in a long session, or any tick at all. Only the edges go negative: a
    // world counts its ticks up from zero.
    private static long ShapedTick(ulong shape, ulong payload) => (shape & 3) switch
    {
        0 => TickEdges[(shape >> 8) & 3],
        1 => (long)(payload & 0xF_FFFF),
        _ => (long)(payload & long.MaxValue),
    };

    /// <summary>
    /// A span the range draw accepts: its low end shaped as a lane is, and its width the one
    /// <paramref name="shape"/> asks for, brought down to what fits above that low end so the span never runs
    /// past the top of a long. A width of one is left a width of one by that, which is the point: the shapes
    /// that name a case keep it.
    /// </summary>
    private static (long Minimum, long Maximum) ShapedSpan(ulong shape, ulong minimumPayload, ulong widthPayload)
    {
        var minimum = ShapedLane(shape, minimumPayload);
        // How far the top of a long is above this low end. The whole range is 2^64 - 1 wide, which only an
        // unsigned number says, so the subtraction wraps and the result is read unsigned.
        var room = unchecked((ulong)(long.MaxValue - minimum));
        if (room == 0)
        {
            // The one low end with no room above it. A span of one value at the very top is what it can be.
            minimum = long.MaxValue - 1;
            room = 1;
        }

        var width = 1 + ((DesiredWidth(shape, widthPayload) - 1) % room);
        return (minimum, unchecked((long)((ulong)minimum + width)));
    }

    // The cases a bounded draw is made of: one value, a die, a width just over half the range (whose refusal
    // threshold is just under half, so about half the keys of that shape send the draw back for another
    // word), the whole range, a power of two (nothing is ever refused), and any width at all. Never zero, so
    // the span is never empty.
    private static ulong DesiredWidth(ulong shape, ulong payload) => ((shape >> 16) & 7) switch
    {
        0 => 1,
        1 => 2 + (payload & 7),
        2 => (1UL << 63) + 1 + (payload & 0xFFFF),
        3 => ulong.MaxValue,
        4 => 1UL << (int)(payload & 63),
        _ => payload | 1,
    };

    /// <summary>
    /// SplitMix64's mixing rounds over the golden-ratio stride times <paramref name="counter"/>, the generator
    /// <see cref="Fixed64FingerprintTests"/> draws its inputs from. Integer multiply, xor and shift only, so
    /// the word is the same on every machine, and a function of the counter alone, so no state is carried
    /// between keys. <see cref="System.Random"/> is not an option - its sequence is not promised to stay the
    /// same between runtimes.
    /// </summary>
    private static ulong Mixed(ulong counter)
    {
        // Vigna's reference splitmix64.c (https://prng.di.unimi.it/splitmix64.c), a fixed-increment version
        // of Java 8's SplittableRandom: its state advances by the stride a call, so the counter-th call sees
        // the stride times the counter.
        unchecked
        {
            var word = counter * 0x9E37_79B9_7F4A_7C15UL;
            word = (word ^ (word >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
            word = (word ^ (word >> 27)) * 0x94D0_49BB_1331_11EBUL;

            return word ^ (word >> 31);
        }
    }

    /// <summary>
    /// Runs the fixed script of allocations and removals and folds every ID the allocator handed out. Each
    /// step allocates or removes by the word the generator gives it, except that nothing is removed when
    /// nothing is alive and nothing is allocated when the world is full, so the script never asks the
    /// allocator for what it refuses and the row is about the IDs rather than about the two refusals
    /// (EntityIdAllocatorLimitTests covers those). A removal takes the live ID the step's second word names
    /// and the last live ID takes its place, so which ID goes is a function of the step alone.
    /// </summary>
    private static Script RunTheScript()
    {
        var allocator = new EntityIdAllocator(ScriptSlotBound);
        var live = new EntityId[ScriptSlotBound];
        var liveCount = 0;
        var script = new Script { Fingerprint = OffsetBasis };
        for (var step = 0; step < ScriptSteps; step++)
        {
            var counter = ScriptWordsFrom + ((ulong)step * WordsPerStep);
            script.StepsWithNothingAlive += liveCount == 0 ? 1 : 0;
            script.StepsWithTheWorldFull += liveCount == ScriptSlotBound ? 1 : 0;
            if (liveCount == 0 || (liveCount < ScriptSlotBound && (Mixed(counter) & 1) == 0))
            {
                var allocated = allocator.Allocate();
                live[liveCount++] = allocated;
                script.Fingerprint = Folded(
                    script.Fingerprint, ((ulong)allocated.Reuse << 32) | (uint)allocated.Slot);
                script.Allocations++;
                script.HighestSlot = allocated.Slot > script.HighestSlot ? allocated.Slot : script.HighestSlot;
                script.HighestReuse =
                    allocated.Reuse > script.HighestReuse ? allocated.Reuse : script.HighestReuse;
            }
            else
            {
                var index = (int)(Mixed(counter + 1) % (ulong)liveCount);
                var removed = live[index];
                live[index] = live[--liveCount];
                allocator.Remove(removed);
                script.Removals++;
            }
        }

        return script;
    }

    // The script's fingerprint and what it did on the way, so the spread it covers is a test of its own.
    private sealed class Script
    {
        public ulong Fingerprint;
        public int Allocations;
        public int Removals;
        public int StepsWithTheWorldFull;
        public int StepsWithNothingAlive;
        public int HighestSlot;
        public uint HighestReuse;
    }

    // One key of the set: what a world would hand RandomSource, plus the span its range draw is asked for.
    private readonly record struct DrawKey(
        ulong Seed, int System, long Lane, long Tick, bool IsChunk, long Minimum, long Maximum);
}
