// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class RandomSourceTests
{
    private const int Keys = 10_000;
    private const int Threads = 8;
    private const int Neighbours = 1_000;

    // The three IDs the engine and the test mod already name parts with, so the keys below are the shape a
    // real system hands in rather than numbers chosen to pass.
    private static readonly NamespacedId[] Systems =
    [
        new("engine:rng-draws"),
        new("engine:entity-ids"),
        new("testmod:pricing"),
    ];

    // A draw must not depend on the order the draws are made in: with one thread per chunk of entities, the
    // order is whatever the machine's cores decided, so a stream that remembered anything between keys would
    // give one machine a different world from another's.
    [Test]
    public void NextBits_OfTheSameKeysDrawnInReverse_IsWhatDrawingThemInOrderGave()
    {
        var inOrder = new ulong[Keys];
        var inReverse = new ulong[Keys];

        for (var key = 0; key < Keys; key++)
        {
            inOrder[key] = FirstDrawOfKey(key);
        }

        for (var key = Keys - 1; key >= 0; key--)
        {
            inReverse[key] = FirstDrawOfKey(key);
        }

        Assert.That(inReverse, Is.EqualTo(inOrder));
    }

    // Eight threads drawing at once is the tick the job scheduler will run. No stream state is shared, so
    // every thread must come back with the same numbers as every other and as the single-threaded pass.
    [Test]
    public void NextBits_OfTheSameKeysFromEightThreadsAtOnce_IsWhatOneThreadGave()
    {
        var expected = new ulong[Keys];
        for (var key = 0; key < Keys; key++)
        {
            expected[key] = FirstDrawOfKey(key);
        }

        var drawn = DrawEveryKeyOnEachOfEightThreads();

        Assert.That(drawn, Is.EqualTo(Enumerable.Repeat(expected, Threads)));
    }

    // The n-th draw is a function of the key and n alone: two systems handed the same key - the same world
    // seed, system, entity and tick - walk the same sequence.
    [Test]
    public void NextBits_FromASecondStreamWithTheSameKey_WalksTheSameSequence()
    {
        var first = RandomSource.ForEntity(new WorldSeed(99), Systems[0], entity: 42, tick: 1_000);
        var second = RandomSource.ForEntity(new WorldSeed(99), Systems[0], entity: 42, tick: 1_000);

        var firstDraws = new[] { first.NextBits(), first.NextBits(), first.NextBits(), first.NextBits() };
        var secondDraws = new[] { second.NextBits(), second.NextBits(), second.NextBits(), second.NextBits() };

        Assert.That(secondDraws, Is.EqualTo(firstDraws));
        Assert.That(firstDraws, Is.Unique);
    }

    // The numbers every machine, every process and every build of the engine must agree on. They were computed
    // by a second implementation of the fold and of squares64, written in another language from Widynski's
    // listing (work/m1-rng-ids/progress.md, T5), so a mistranscribed round here cannot pass. The edges are in:
    // seed 0 and its maximum, tick 0 and long.MaxValue, and entity -1, which the fold takes as a 64-bit
    // pattern rather than refusing it.
    [TestCase(99UL, "engine:rng-draws", 42L, 1_000L, 0x642A_74E6_E611_77A1UL)]
    [TestCase(0UL, "engine:rng-draws", 0L, 0L, 0xAE88_F0E6_B01B_14ADUL)]
    [TestCase(ulong.MaxValue, "engine:rng-draws", -1L, long.MaxValue, 0x95E4_DB38_5D8A_F2FBUL)]
    [TestCase(7UL, "testmod:pricing", 1_000_000L, 123_456_789L, 0xE3AE_13BF_EFFF_8189UL)]
    public void NextBits_OfAnEntityKeyNamedInTheTest_IsTheNumberEveryMachineAgreesOn(
        ulong seed, string system, long entity, long tick, ulong expected)
    {
        var source = RandomSource.ForEntity(new WorldSeed(seed), new NamespacedId(system), entity, tick);

        Assert.That(source.NextBits(), Is.EqualTo(expected));
    }

    [TestCase(99UL, "engine:rng-draws", 42L, 1_000L, 0x34A0_A6D9_8A01_6AA5UL)]
    [TestCase(0UL, "engine:rng-draws", 0L, 0L, 0x5540_08A3_EC5D_9113UL)]
    public void NextBits_OfAChunkKeyNamedInTheTest_IsTheNumberEveryMachineAgreesOn(
        ulong seed, string system, long chunk, long tick, ulong expected)
    {
        var source = RandomSource.ForChunk(new WorldSeed(seed), new NamespacedId(system), chunk, tick);

        Assert.That(source.NextBits(), Is.EqualTo(expected));
    }

    // The draw index must enter the key the same way everywhere too, so the second draw of a named key is
    // pinned beside the first.
    [Test]
    public void NextBits_ASecondTimeForAKeyNamedInTheTest_IsTheNumberEveryMachineAgreesOn()
    {
        var source = RandomSource.ForEntity(new WorldSeed(99), Systems[0], entity: 42, tick: 1_000);
        source.NextBits();

        Assert.That(source.NextBits(), Is.EqualTo(0x90FA_DC62_C6DA_72F9UL));
    }

    // Every part of the key must reach the draw. A part that was dropped, or folded in so weakly that
    // neighbouring values land on the same number, would give two entities, two ticks or two worlds the same
    // random numbers - the bug a game would see as "every town rolled the same harvest".
    [Test]
    public void NextBits_OfOneThousandNeighbouringSeeds_IsADifferentNumberForEachOfThem()
    {
        var draws = FirstDrawOfEachNeighbour(
            number => RandomSource.ForEntity(new WorldSeed((ulong)number), Systems[0], entity: 42, tick: 1_000));

        Assert.That(draws, Is.Unique);
    }

    [Test]
    public void NextBits_OfOneThousandNeighbouringTicks_IsADifferentNumberForEachOfThem()
    {
        var draws = FirstDrawOfEachNeighbour(
            number => RandomSource.ForEntity(new WorldSeed(99), Systems[0], entity: 42, tick: number));

        Assert.That(draws, Is.Unique);
    }

    [Test]
    public void NextBits_OfOneThousandNeighbouringEntities_IsADifferentNumberForEachOfThem()
    {
        var draws = FirstDrawOfEachNeighbour(
            number => RandomSource.ForEntity(new WorldSeed(99), Systems[0], entity: number, tick: 1_000));

        Assert.That(draws, Is.Unique);
    }

    [Test]
    public void NextBits_OfOneThousandNeighbouringChunks_IsADifferentNumberForEachOfThem()
    {
        var draws = FirstDrawOfEachNeighbour(
            number => RandomSource.ForChunk(new WorldSeed(99), Systems[0], chunk: number, tick: 1_000));

        Assert.That(draws, Is.Unique);
    }

    // A system ID cannot be moved by one, so the neighbours here are the names a system actually has: one
    // thousand IDs a character apart. Adding a mod must not change what an engine system draws, which is only
    // true if the system's identity reaches the draw.
    [Test]
    public void NextBits_OfOneThousandSystemIdsACharacterApart_IsADifferentNumberForEachOfThem()
    {
        var draws = FirstDrawOfEachNeighbour(number => RandomSource.ForEntity(
            new WorldSeed(99),
            new NamespacedId(FormattableString.Invariant($"engine:sys{number}")),
            entity: 42,
            tick: 1_000));

        Assert.That(draws, Is.Unique);
    }

    // The job scheduler numbers its chunks from 0 and entities are numbered from 0 too, so without something
    // telling the two apart a chunk's draws would be some entity's draws.
    [Test]
    public void NextBits_OfAChunkAndAnEntityCarryingTheSameNumber_AreDifferentNumbers()
    {
        var entities = FirstDrawOfEachNeighbour(
            number => RandomSource.ForEntity(new WorldSeed(99), Systems[0], entity: number, tick: 1_000));
        var chunks = FirstDrawOfEachNeighbour(
            number => RandomSource.ForChunk(new WorldSeed(99), Systems[0], chunk: number, tick: 1_000));

        Assert.That(chunks.Intersect(entities), Is.Empty);
    }

    // An entity ID is what a system has in its hand when it draws for an entity, so the stream takes one
    // directly. Two live entities must never share a stream: one town's harvest may not be the next town's.
    [Test]
    public void NextBits_OfTwoEntityIdsAliveAtOnce_AreDifferentNumbers()
    {
        var allocator = new EntityIdAllocator(8);
        var first = allocator.Allocate();
        var second = allocator.Allocate();

        var draws = new[] { DrawFor(first), DrawFor(second) };

        Assert.That(draws, Is.Unique);
    }

    // The entity that took a slot over is a new entity, not the one that was there: its draws must be its
    // own, or a town rebuilt on a razed town's slot would roll the razed town's numbers.
    [Test]
    public void NextBits_OfTwoReusesOfOneSlot_AreDifferentNumbers()
    {
        var allocator = new EntityIdAllocator(8);
        var before = allocator.Allocate();
        allocator.Remove(before);
        var now = allocator.Allocate();

        var draws = new[] { DrawFor(before), DrawFor(now) };

        Assert.That(draws, Is.Unique);
    }

    // How an ID enters the key: as the 64-bit number its slot and reuse counter make, the slot in the low
    // half and the counter in the high one. Pinned against the entity number the same bits stand for, whose
    // draws a second implementation of the fold already pinned above.
    [Test]
    public void NextBits_OfAnEntityId_IsWhatTheNumberItsSlotAndReuseMakeGives()
    {
        var id = EntityId.Parse("42#1");
        var asANumber = RandomSource.ForEntity(
            new WorldSeed(99), Systems[0], entity: 42L + (1L << 32), tick: 1_000);

        var draw = DrawFor(id);

        Assert.That(draw, Is.EqualTo(asANumber.NextBits()));
    }

    private static ulong DrawFor(EntityId entity) =>
        RandomSource.ForEntity(new WorldSeed(99), Systems[0], entity, tick: 1_000).NextBits();

    private static ulong[] FirstDrawOfEachNeighbour(Func<long, RandomSource> sourceOf)
    {
        var draws = new ulong[Neighbours];
        for (var number = 0; number < Neighbours; number++)
        {
            draws[number] = sourceOf(number).NextBits();
        }

        return draws;
    }

    private static ulong FirstDrawOfKey(int key) => StreamOfKey(key).NextBits();

    // One key per index, every part of it moving: a stream that dropped a part would give the same draw twice
    // somewhere in the 10,000.
    private static RandomSource StreamOfKey(int key) => RandomSource.ForEntity(
        new WorldSeed((ulong)(1_000 + key)),
        Systems[key % Systems.Length],
        entity: key * 7L,
        tick: key * 3L);

    private static ulong[][] DrawEveryKeyOnEachOfEightThreads()
    {
        var drawn = new ulong[Threads][];
        var threads = new Thread[Threads];
        for (var number = 0; number < Threads; number++)
        {
            var mine = number;
            threads[mine] = new Thread(() =>
            {
                var values = new ulong[Keys];
                for (var key = 0; key < Keys; key++)
                {
                    values[key] = FirstDrawOfKey(key);
                }

                drawn[mine] = values;
            });
        }

        Array.ForEach(threads, thread => thread.Start());
        Array.ForEach(threads, thread => thread.Join());
        return drawn;
    }
}
