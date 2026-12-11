// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A world restored from a snapshot: the state hash of the world the snapshot was taken from, every piece of
/// state that lives outside the stores, and the refusal of a world whose stores are not the snapshot's
/// (work/m2-snapshots/goal.md, "Restore and carrying on without a session").
/// </summary>
public class WorldRestoreTests
{
    private const int FewTicks = 4;

    [Test]
    public void RestoreInto_AWorldBuiltFromTheSameModulesAndInputs_GivesItTheSavedWorldsStateHash()
    {
        using var saving = new SnapshotHost();
        var saved = Advanced(saving, FewTicks);
        var snapshot = WorldSnapshot.Of(saved);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        snapshot.RestoreInto(loaded);

        Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(saved.FinalStateHash()));
    }

    // T4's list test, carried through a restore: every piece of world state that lives outside the stores
    // comes back. A piece found later joins this test. The bug it catches is a restore that leaves one of
    // them behind, which a hash of the stores alone would not show.
    [Test]
    public void RestoreInto_AWorldBuiltFromTheSameModulesAndInputs_GivesItEveryPieceOfStateOutsideTheStores()
    {
        using var saving = new SnapshotHost();
        var saved = Advanced(saving, FewTicks);
        Post(saved, tick: FewTicks + 1, slot: 1, sequence: 4, row: 1, amount: 5);
        Post(saved, tick: FewTicks + 3, slot: 0, sequence: 9, row: 2, amount: 7);
        var snapshot = WorldSnapshot.Of(saved);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        snapshot.RestoreInto(loaded);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Tick, Is.EqualTo(saved.Tick), "the tick");
            Assert.That(loaded.Seed.Value, Is.EqualTo(saved.Seed.Value), "the world seed");
            Assert.That(
                loaded.Entities.ReuseCounters.ToArray(),
                Is.EqualTo(saved.Entities.ReuseCounters.ToArray()),
                "every reuse counter");
            Assert.That(
                WorldLook.FreeSlotsOf(loaded),
                Is.EqualTo(WorldLook.FreeSlotsOf(saved)),
                "the free slots in their order");
            Assert.That(
                WorldLook.Queued(loaded),
                Is.EqualTo(WorldLook.Queued(saved)),
                "the queued commands in apply order with their bytes");
            Assert.That(WorldLook.MarksOf(loaded), Is.EqualTo(WorldLook.MarksOf(saved)), "each store's written mark");
            Assert.That(
                WorldLook.HexOfTheStores(loaded), Is.EqualTo(WorldLook.HexOfTheStores(saved)), "every store's bytes");
        });
    }

    // The invariant the bare-entity probe broke (work/m2-snapshots/progress.md, T12): every live entity has
    // a row in some table, because every archetype has a component and a component's bytes carry its rows'
    // entity IDs. The bug it catches is a restore that puts an entity's ID back as alive without its row -
    // the probe's world had three live entities and no row for any of them, and the tick after its restore
    // hashed differently from the run the snapshot came from.
    [Test]
    public void RestoreInto_AWorldBuiltFromTheSameModule_LeavesEveryLiveEntityWithARowTheWorldsQueryVisits()
    {
        using var saving = new SnapshotHost();
        var savedTrade = new TradeModule();
        var saved = Advanced(saving, FewTicks, savedTrade);
        var snapshot = WorldSnapshot.Of(saved);
        using var loading = new SnapshotHost();
        var loadedTrade = new TradeModule();
        var loaded = loading.Build(loadedTrade);

        snapshot.RestoreInto(loaded);

        Assert.Multiple(() =>
        {
            Assert.That(
                WorldLook.RowsVisitedBy(savedTrade.Everything),
                Is.EqualTo(saved.Entities.LiveCount),
                "the saved world's rows against its live entities");
            Assert.That(
                WorldLook.RowsVisitedBy(loadedTrade.Everything),
                Is.EqualTo(loaded.Entities.LiveCount),
                "the restored world's rows against its live entities");
            Assert.That(
                WorldLook.RowsVisitedBy(loadedTrade.Everything),
                Is.EqualTo(WorldLook.RowsVisitedBy(savedTrade.Everything)),
                "the restored world's rows against the saved world's");
        });
    }

    // "b:stock" is a store of the world and of no snapshot the trade module's world gives: a restore that
    // read the stores by position rather than by ID would put the trade module's bytes into it.
    [Test]
    public void RestoreInto_AWorldWithAStoreTheSnapshotHasNot_IsRefusedNamingThatStore()
    {
        using var saving = new SnapshotHost();
        var snapshot = WorldSnapshot.Of(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule(), new ExtraStoreModule());

        var failure = Assert.Throws<ByteFormatException>(() => snapshot.RestoreInto(loaded));

        Assert.That(failure.Message, Does.Contain("'b:stock'").And.Contain("the saved world has not"));
    }

    [Test]
    public void RestoreInto_AWorldWithoutAStoreTheSnapshotHas_IsRefusedNamingThatStore()
    {
        using var saving = new SnapshotHost();
        var saved = saving.Build(new TradeModule(), new ExtraStoreModule());
        saved.Advance();
        var snapshot = WorldSnapshot.Of(saved);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        var failure = Assert.Throws<ByteFormatException>(() => snapshot.RestoreInto(loaded));

        Assert.That(failure.Message, Does.Contain("'b:stock'").And.Contain("this world has not"));
    }

    [Test]
    public void RestoreInto_AWorldWhoseStoreIsOfAnotherSize_IsRefusedNamingTheStoreAndWhatItWrites()
    {
        using var saving = new SnapshotHost();
        var snapshot = WorldSnapshot.Of(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule(ledgerRows: TradeModule.LedgerRows * 2));

        var failure = Assert.Throws<ByteFormatException>(() => snapshot.RestoreInto(loaded));

        Assert.That(
            failure.Message, Does.Contain("'a:ledger'").And.Contain("8 rows").And.Contain("152").And.Contain("88"));
    }

    [Test]
    public void RestoreInto_AWorldWhoseStoreHasAnotherByteForm_IsRefusedNamingTheStoreAndTheColumn()
    {
        using var saving = new SnapshotHost();
        var snapshot = WorldSnapshot.Of(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule(ledgerRate: typeof(long)));

        var failure = Assert.Throws<ByteFormatException>(() => snapshot.RestoreInto(loaded));

        Assert.That(failure.Message, Does.Contain("'a:ledger'").And.Contain("column 1"));
    }

    // The ledger is the second store in store order, so a restore that read the stores one by one as it
    // checked them would have replaced the first one before it reached the ledger it refuses.
    [Test]
    public void RestoreInto_AWorldItRefuses_LeavesEveryPieceOfThatWorldsStateAsItWas()
    {
        using var saving = new SnapshotHost();
        var snapshot = WorldSnapshot.Of(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        var loaded = Advanced(loading, FewTicks + 3, new TradeModule(ledgerRows: TradeModule.LedgerRows * 2));
        Post(loaded, tick: FewTicks + 9, slot: 0, sequence: 1, row: 1, amount: 3);
        var hash = WorldLook.StateHashOf(loaded);
        var bytes = WorldLook.HexOfTheStores(loaded);

        Assert.Throws<ByteFormatException>(() => snapshot.RestoreInto(loaded));

        Assert.Multiple(() =>
        {
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(hash), "the state hash");
            Assert.That(WorldLook.HexOfTheStores(loaded), Is.EqualTo(bytes), "every store's bytes");
            Assert.That(loaded.Tick, Is.EqualTo(FewTicks + 3), "the tick");
            Assert.That(loaded.QueuedCommandCount, Is.EqualTo(1), "the commands it had queued");
        });
    }

    // The seed is a build input and not state a restore replaces: a loaded world whose draws differ from the
    // saved run's is one that would drift away from it with no store of it ever disagreeing at the load.
    [Test]
    public void RestoreInto_AWorldBuiltWithAnotherSeed_IsRefusedNamingBothSeeds()
    {
        using var saving = new SnapshotHost();
        var snapshot = WorldSnapshot.Of(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost(seed: 7);
        var loaded = loading.Build(new TradeModule());

        var failure = Assert.Throws<ByteFormatException>(() => snapshot.RestoreInto(loaded));

        Assert.That(failure.Message, Does.Contain("7").And.Contain("20261210"));
    }

    [Test]
    public void RestoreInto_AWorldWhoseTickIsRunning_FailsNamingTheSystemAndTheTick()
    {
        using var saving = new SnapshotHost();
        var snapshot = WorldSnapshot.Of(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        World? loaded = null;
        loaded = loading.Build(new TradeModule(), new ActingModule((in SystemContext _) => snapshot.RestoreInto(loaded!)));

        var failure = Assert.Throws<InvalidOperationException>(loaded.Advance);

        Assert.That(failure.Message, Does.Contain("'b:acting'").And.Contain("tick 0"));
    }

    private static World Advanced(SnapshotHost host, int ticks) => Advanced(host, ticks, new TradeModule());

    private static World Advanced(SnapshotHost host, int ticks, TradeModule trade)
    {
        var world = host.Build(trade);
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return world;
    }

    private static void Post(World world, long tick, int slot, long sequence, int row, long amount) =>
        world.Submit(TradeModule.PostId, slot, tick, sequence, new Posting(row, amount), Posting.Write);
}
