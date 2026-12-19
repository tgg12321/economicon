// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Hashing;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Sim.Tests;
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
        Assert.That(WorldLook.HexOfTheStores(snapshot), Is.EqualTo(WorldLook.HexOfTheStores(world)));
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

    // A dense content ID means nothing outside the run that gave it (moddability rule, "Stable, namespaced
    // identity"), so a save read after a pack moved can only put its references right from the names. The
    // bug this catches is a snapshot whose table numbers the stores alone: every content reference in its
    // bytes would then be a number no table maps.
    [Test]
    public void Ids_OfASnapshotOfAWorldBuiltOverAPack_NamesEveryDefTheWorldHoldsByItsPackAndName()
    {
        var defs = SampleContent.Loaded();
        using var host = new SnapshotHost(defs: defs);
        var world = Advanced(host, 1);

        var snapshot = WorldSnapshot.Of(world);

        Assert.That(snapshot.Ids.TryGetSection(IdTable.ContentSection, out var content), Is.True);
        Assert.That(content!.Count, Is.EqualTo(SampleContent.Defs));
        Assert.That(
            Enumerable.Range(0, content.Count).Select(entry => SampleContent.SlotOf(defs, content.NameAt(entry))),
            Is.EqualTo(Enumerable.Range(0, content.Count).Select(content.DenseIdAt)));
    }

    // A world a host hands no content has no dense content ID to map, and a section with no entry says
    // nothing a missing section does not.
    [Test]
    public void Ids_OfASnapshotOfAWorldBuiltOverNoPack_HasTheStoreSectionAlone()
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
        Assert.That(WorldLook.Queued(snapshot), Is.EqualTo(WorldLook.Queued(world)));
        Assert.That(WorldLook.Queued(snapshot)[0], Does.Contain("tick 5").And.Contain("slot 0"));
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
        using var host = new SnapshotHost(
            checkpointInterval: 2, storeHashInterval: 2, hashesEveryStoreEveryTick: false);
        var world = Advanced(host, FewTicks);
        var snapshot = WorldSnapshot.Of(world);

        var marks = new bool[snapshot.StoreCount];
        for (var at = 0; at < marks.Length; at++)
        {
            marks[at] = snapshot.GetStore(at).WrittenSinceItsLastHash;
        }

        Assert.That(marks, Is.EqualTo(WorldLook.MarksOf(world)));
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

    // The adversary's probe (work/m2-snapshots/progress.md, T12): an entity of an archetype with no
    // component has a row in no store, so a snapshot could neither hold it nor put it back, and a restore
    // left the world saying it was alive while its own query visited no row of it and the next tick's hash
    // diverged. Such a world is now refused where the archetype is registered, before a tick has run, so
    // nothing of it is snapshotted or restored.
    [Test]
    public void Build_OfAWorldWhoseModuleSpawnsEntitiesOfAnArchetypeWithNoComponent_IsRefusedBeforeAnyTick()
    {
        using var host = new SnapshotHost();

        var failure = Assert.Throws<WorldLoadException>(() => host.Build(new BareEntityModule()));

        Assert.That(
            failure.Message,
            Does.Contain("'b:bare'").And.Contain("at least one component").And.Contain("snapshot"));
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
            Assert.That(FreeSlotsOf(snapshot), Is.EqualTo(WorldLook.FreeSlotsOf(world)), "the free slots in their order");
            Assert.That(
                WorldLook.Queued(snapshot), Is.EqualTo(WorldLook.Queued(world)), "the queued commands in apply order with their bytes");
            Assert.That(WorldLook.MarksOf(snapshot), Is.EqualTo(WorldLook.MarksOf(world)), "each store's written mark");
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
        var before = WorldLook.HexOfTheStores(snapshot);
        world.Advance();

        snapshot.TakeAgain();

        Assert.That(snapshot.Tick, Is.EqualTo(FewTicks + 1));
        Assert.That(WorldLook.HexOfTheStores(snapshot), Is.Not.EqualTo(before));
        Assert.That(WorldLook.HexOfTheStores(snapshot), Is.EqualTo(WorldLook.HexOfTheStores(world)));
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
