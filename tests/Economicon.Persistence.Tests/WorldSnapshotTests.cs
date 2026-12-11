// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.IO.Hashing;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A snapshot of a whole world taken between two ticks: every store's byte form, the ID table that numbers
/// them, and the state that lives outside the stores (work/m2-snapshots/goal.md, "A snapshot of the whole
/// world").
/// </summary>
public class WorldSnapshotTests
{
    private const int FewTicks = 4;

    private static readonly string[] StoresInIdOrder =
        ["a:heights", "a:ledger", "a:tons", "engine:entity-ids", "engine:tunables"];

    // After four ticks of a world whose hash ticks are two apart, by store in ID order: the two tables and
    // the component the module's system writes every tick are marked; so is the tunables store, which the
    // engine's own command step declares to write; and the entity IDs are not, because the module spawns no
    // cart in tick 3.
    private static readonly bool[] MarksAfterFewTicks = [true, true, true, false, true];

    [Test]
    public void Of_OfAWorldThatHasRunSomeTicks_HoldsItsTickAndItsSeed()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);

        var snapshot = WorldSnapshot.Of(world);

        Assert.That(snapshot.Tick, Is.EqualTo(FewTicks));
        Assert.That(snapshot.Seed.Value, Is.EqualTo(world.Seed.Value));
    }

    [Test]
    public void Of_OfAWorldOfEveryStoreKind_HoldsEveryStoresByteForm()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);

        var snapshot = WorldSnapshot.Of(world);

        Assert.That(snapshot.StoreCount, Is.EqualTo(world.StoreCount));
        Assert.That(Ids(snapshot), Is.EqualTo(StoresInIdOrder));
        Assert.That(HexOfTheStores(snapshot), Is.EqualTo(HexOfTheStores(world)));
    }

    // The item goal.md calls "Same bytes as the hash": the bytes the snapshot holds are the bytes M1 hashes,
    // so a loaded world's stores can be compared with the trail of the run the snapshot came from. The bug
    // this catches is a snapshot that copies a store any other way than through its own byte form.
    [Test]
    public void GetStore_OfEverySnapshottedStore_HoldsBytesThatHashToItsHashInTheTrailAtTheSnapshotsTick()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        var snapshot = WorldSnapshot.Of(world);

        var hashed = new (NamespacedId Store, ulong Hash)[snapshot.StoreCount];
        for (var at = 0; at < hashed.Length; at++)
        {
            var store = snapshot.GetStore(at);
            hashed[at] = (store.Id, XxHash3.HashToUInt64(store.Bytes));
        }

        Assert.That(hashed, Is.EqualTo(TrailOfTheLatestHashTick(world)));
    }

    [Test]
    public void Ids_OfASnapshot_NumbersTheWorldsStoresInTheOrderTheWorldHasThem()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, 1);

        var snapshot = WorldSnapshot.Of(world);

        Assert.That(snapshot.Ids.TryGetSection(IdTable.StoreSection, out var stores), Is.True);
        Assert.That(stores!.Count, Is.EqualTo(world.StoreCount));
        Assert.That(
            Enumerable.Range(0, stores.Count).Select(entry => (stores.DenseIdAt(entry), stores.NameAt(entry).ToString())),
            Is.EqualTo(Enumerable.Range(0, world.StoreCount).Select(at => (at, world.GetStore(at).Id.ToString()))));
    }

    // The content section is M3's to fill (goal.md, Out): until then a snapshot's table numbers the stores
    // and nothing else, so nothing reads a dense content ID no table maps.
    [Test]
    public void Ids_OfASnapshotTakenBeforeTheContentDatabaseExists_HasTheStoreSectionAlone()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, 1);

        var snapshot = WorldSnapshot.Of(world);

        Assert.That(snapshot.Ids.SectionCount, Is.EqualTo(1));
        Assert.That(snapshot.Ids.SectionAt(0).Id, Is.EqualTo(IdTable.StoreSection));
    }

    [Test]
    public void Of_OfAWorldWithCommandsQueuedForLaterTicks_HoldsThemInApplyOrderWithTheirPayloadBytes()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        Post(world, tick: FewTicks + 2, slot: 1, sequence: 7, row: 1, amount: 50);
        Post(world, tick: FewTicks + 1, slot: 0, sequence: 3, row: 2, amount: 20);
        Post(world, tick: FewTicks + 1, slot: 2, sequence: 1, row: 3, amount: 30);

        var snapshot = WorldSnapshot.Of(world);

        Assert.That(snapshot.QueuedCommandCount, Is.EqualTo(3));
        Assert.That(Queued(snapshot), Is.EqualTo(QueuedOfTheWorld(world)));
        Assert.That(Queued(snapshot)[0], Does.Contain("tick 5").And.Contain("slot 0"));
    }

    [Test]
    public void Of_OfAWorldWithNothingQueued_HoldsNoCommand()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);

        var snapshot = WorldSnapshot.Of(world);

        Assert.That(snapshot.QueuedCommandCount, Is.Zero);
    }

    // With a hash tick every other tick, the stores a system wrote in the tick between two hash ticks are
    // marked and the stores nothing wrote are not: the mark is per store, and a snapshot that dropped it
    // would make a loaded world hash stores the saved world would have given the hash it had.
    [Test]
    public void GetStore_OfEverySnapshottedStore_HoldsTheWrittenMarkTheWorldsStoreHas()
    {
        using var host = new SnapshotHost(hashInterval: 2);
        var world = Advanced(host, FewTicks);
        var snapshot = WorldSnapshot.Of(world);

        var marks = new bool[snapshot.StoreCount];
        for (var at = 0; at < marks.Length; at++)
        {
            marks[at] = snapshot.GetStore(at).WrittenSinceItsLastHash;
        }

        Assert.That(marks, Is.EqualTo(MarksOf(world)));
        Assert.That(marks, Is.EqualTo(MarksAfterFewTicks));
    }

    [Test]
    public void Of_AskedForWhileATickRuns_FailsNamingTheSystemAndTheTick()
    {
        using var host = new SnapshotHost();
        World? world = null;
        world = host.Build(new ActingModule((in SystemContext _) => WorldSnapshot.Of(world!)));

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:acting'").And.Contain("tick 0"));
    }

    // A sim event lives for the tick that published it, so a snapshot keeps none and checks instead that
    // none is waiting (design section 4.7).
    [Test]
    public void Of_AskedForWhileASimEventIsWaitingToBeRead_FailsNamingTheEventQueue()
    {
        using var host = new SnapshotHost();
        World? world = null;
        ActingModule? acting = null;
        acting = new ActingModule((in SystemContext context) =>
        {
            acting!.Signal.Publish(in context, 1);
            WorldSnapshot.Of(world!);
        });
        world = host.Build(acting);

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("sim event queue").And.Contain("'b:acting'"));
    }

    // The spawns and removals a tick records are applied in that tick, so a snapshot keeps none and checks
    // instead that none is waiting (design section 4.4).
    [Test]
    public void Of_AskedForWhileASpawnIsWaitingToBeApplied_FailsNamingTheEntityCommandBuffer()
    {
        using var host = new SnapshotHost();
        var trade = new TradeModule();
        World? world = null;
        world = host.Build(
            trade,
            new ActingModule(
                (in SystemContext context) =>
                {
                    context.Spawn(trade.Cart);
                    WorldSnapshot.Of(world!);
                },
                TradeModule.TonsId));

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("entity command buffer").And.Contain("'b:acting'"));
    }

    // The list goal.md asks for: every piece of world state that lives outside the stores. A piece found
    // later joins this test, and T5 extends it through a restore.
    [Test]
    public void Of_OfAWorld_HoldsEveryPieceOfStateThatLivesOutsideTheStores()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        Post(world, tick: FewTicks + 1, slot: 1, sequence: 4, row: 1, amount: 5);

        var snapshot = WorldSnapshot.Of(world);

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.Tick, Is.EqualTo(world.Tick), "the tick");
            Assert.That(snapshot.Seed.Value, Is.EqualTo(world.Seed.Value), "the world seed");
            Assert.That(
                ReuseCountersOf(snapshot), Is.EqualTo(world.Entities.ReuseCounters.ToArray()), "every reuse counter");
            Assert.That(FreeSlotsOf(snapshot), Is.EqualTo(FreeSlotsOf(world)), "the free slots in their order");
            Assert.That(
                Queued(snapshot), Is.EqualTo(QueuedOfTheWorld(world)), "the queued commands in apply order with their bytes");
            Assert.That(MarksOf(snapshot), Is.EqualTo(MarksOf(world)), "each store's written mark");
        });
    }

    // The buffers are the snapshot's own and are filled again, so a host takes one snapshot after another
    // without the first one's bytes being mistaken for the second's.
    [Test]
    public void TakeAgain_AfterTheWorldAdvanced_HoldsTheLaterTicksState()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        var snapshot = WorldSnapshot.Of(world);
        var before = HexOfTheStores(snapshot);
        world.Advance();

        snapshot.TakeAgain();

        Assert.That(snapshot.Tick, Is.EqualTo(FewTicks + 1));
        Assert.That(HexOfTheStores(snapshot), Is.Not.EqualTo(before));
        Assert.That(HexOfTheStores(snapshot), Is.EqualTo(HexOfTheStores(world)));
    }

    [TestCase(-1)]
    [TestCase(5)]
    public void GetStore_WithAnIndexTheSnapshotHasNoStoreAt_Throws(int index)
    {
        using var host = new SnapshotHost();
        var snapshot = WorldSnapshot.Of(Advanced(host, 1));

        Assert.Throws<ArgumentOutOfRangeException>(() => _ = snapshot.GetStore(index).Id);
    }

    [Test]
    public void GetQueuedCommand_WithAnIndexTheSnapshotHasNoCommandAt_Throws()
    {
        using var host = new SnapshotHost();
        var snapshot = WorldSnapshot.Of(Advanced(host, 1));

        Assert.Throws<ArgumentOutOfRangeException>(() => _ = snapshot.GetQueuedCommand(0).Type);
    }

    private static World Advanced(SnapshotHost host, int ticks)
    {
        var world = host.Build(new TradeModule());
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return world;
    }

    private static void Post(World world, long tick, int slot, long sequence, int row, long amount) =>
        world.Submit(TradeModule.PostId, slot, tick, sequence, new Posting(row, amount), Posting.Write);

    private static string[] Ids(WorldSnapshot snapshot)
    {
        var ids = new string[snapshot.StoreCount];
        for (var at = 0; at < ids.Length; at++)
        {
            ids[at] = snapshot.GetStore(at).Id.ToString();
        }

        return ids;
    }

    private static string[] HexOfTheStores(WorldSnapshot snapshot)
    {
        var hex = new string[snapshot.StoreCount];
        for (var at = 0; at < hex.Length; at++)
        {
            var store = snapshot.GetStore(at);
            hex[at] = store.Id + " " + Convert.ToHexString(store.Bytes);
        }

        return hex;
    }

    private static string[] HexOfTheStores(World world)
    {
        var hex = new string[world.StoreCount];
        for (var at = 0; at < hex.Length; at++)
        {
            var store = world.GetStore(at);
            hex[at] = store.Id + " " + Convert.ToHexString(BytesOf(store));
        }

        return hex;
    }

    private static bool[] MarksOf(WorldSnapshot snapshot)
    {
        var marks = new bool[snapshot.StoreCount];
        for (var at = 0; at < marks.Length; at++)
        {
            marks[at] = snapshot.GetStore(at).WrittenSinceItsLastHash;
        }

        return marks;
    }

    private static bool[] MarksOf(World world)
    {
        var marks = new bool[world.StoreCount];
        for (var at = 0; at < marks.Length; at++)
        {
            marks[at] = world.GetStore(at).WrittenSinceItsLastHash;
        }

        return marks;
    }

    private static byte[] BytesOf(IStateStore store)
    {
        var written = new ArrayBufferWriter<byte>();
        store.WriteBytes(written);
        return written.WrittenSpan.ToArray();
    }

    // Every store's hash at the latest hash tick the world closed, in the trail's own order.
    private static (NamespacedId Store, ulong Hash)[] TrailOfTheLatestHashTick(World world)
    {
        var trail = world.HashTrail;
        var latest = trail[trail.Count - 1].Tick;
        var entries = new List<(NamespacedId, ulong)>();
        for (var at = 0; at < trail.Count; at++)
        {
            if (trail[at].Tick == latest)
            {
                entries.Add((trail[at].Store, trail[at].Hash));
            }
        }

        return [.. entries];
    }

    private static string[] Queued(WorldSnapshot snapshot)
    {
        var queued = new string[snapshot.QueuedCommandCount];
        for (var at = 0; at < queued.Length; at++)
        {
            queued[at] = Line(snapshot.GetQueuedCommand(at));
        }

        return queued;
    }

    private static string[] QueuedOfTheWorld(World world)
    {
        var queued = new string[world.QueuedCommandCount];
        for (var at = 0; at < queued.Length; at++)
        {
            queued[at] = Line(world.GetQueuedCommand(at));
        }

        return queued;
    }

    private static string Line(in Command command) => string.Create(
        CultureInfo.InvariantCulture,
        $"{command.Type} slot {command.PlayerSlot} tick {command.TargetTick} sequence {command.Sequence} "
        + $"payload {Convert.ToHexString(command.Payload)}");

    // The entity ID store's byte form (src/Economicon.Sim/EntityIdStore.cs): the version, the free count,
    // the slot count, one reuse counter a slot, zeros up to a multiple of eight, then the free slots.
    private static uint[] ReuseCountersOf(WorldSnapshot snapshot)
    {
        var reader = new ByteReader(EntityIdBytes(snapshot));
        _ = reader.ReadUInt32("version");
        _ = reader.ReadUInt32("free count");
        var counters = new uint[(int)reader.ReadUInt64("slot count")];
        for (var slot = 0; slot < counters.Length; slot++)
        {
            counters[slot] = reader.ReadUInt32("reuse counter");
        }

        return counters;
    }

    private static int[] FreeSlotsOf(WorldSnapshot snapshot)
    {
        var reader = new ByteReader(EntityIdBytes(snapshot));
        _ = reader.ReadUInt32("version");
        var freeSlots = new int[(int)reader.ReadUInt32("free count")];
        var slots = (int)reader.ReadUInt64("slot count");
        _ = reader.ReadRawBytes("reuse counters", slots * sizeof(uint));
        _ = reader.ReadRawBytes("counter padding", (8 - ((slots * sizeof(uint)) % 8)) % 8);
        for (var slot = 0; slot < freeSlots.Length; slot++)
        {
            freeSlots[slot] = reader.ReadInt32("free slot");
        }

        return freeSlots;
    }

    private static int[] FreeSlotsOf(World world)
    {
        var free = new int[world.Entities.ReuseCounters.Length];
        return free.AsSpan(0, world.Entities.CopyFreeSlots(free)).ToArray();
    }

    private static byte[] EntityIdBytes(WorldSnapshot snapshot)
    {
        var wanted = new NamespacedId("engine:entity-ids");
        for (var at = 0; at < snapshot.StoreCount; at++)
        {
            var store = snapshot.GetStore(at);
            if (store.Id == wanted)
            {
                return store.Bytes.ToArray();
            }
        }

        throw new InvalidOperationException("The snapshot has no store of the world's entity IDs.");
    }
}
