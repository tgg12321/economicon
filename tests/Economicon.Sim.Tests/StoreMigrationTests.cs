// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Restoring a world from a save whose stores are at older versions than the running build's: the chain of
/// steps a module registered runs in order, and a version the build cannot bring up is refused before any
/// store is written.
/// </summary>
public class StoreMigrationTests
{
    private const string Bank = "a:bank";
    private const string Ledger = "a:ledger";

    [Test]
    public void Restore_OfAStoreOneVersionBehind_RunsItsModulesMigration()
    {
        using var host = new WorldHost(checksStoreAccess: false);
        var module = Module(versions: [(Ledger, 2)], migrations: [(Ledger, 1, TimesTen)]);
        var world = host.Build([module]);
        module.Stores[0].Write<long>(StoresModule.Column)[0] = 3;
        var saved = SavedWorldState.Of(world);
        module.Stores[0].Write<long>(StoresModule.Column)[0] = 0;

        world.Restore(saved, SavedAt(world, Ledger, 1));

        Assert.That(module.Stores[0].Read<long>(StoresModule.Column)[0], Is.EqualTo(30));
    }

    // The bug this catches: a restored state hash taken from the saved bytes rather than from the ones the
    // store now holds, which reports the state before the migration for a save a step brought up.
    [Test]
    public void Restore_OfAStoreOneVersionBehind_LeavesTheStateHashTheMigratedStoresOwn()
    {
        using var host = new WorldHost(checksStoreAccess: false);
        var module = Module(versions: [(Ledger, 2)], migrations: [(Ledger, 1, TimesTen)]);
        var world = host.Build([module]);
        module.Stores[0].Write<long>(StoresModule.Column)[0] = 3;
        var saved = SavedWorldState.Of(world);

        world.Restore(saved, SavedAt(world, Ledger, 1));

        Assert.That(world.FinalStateHash(), Is.EqualTo(world.StateHashNow()));
    }

    [Test]
    public void Restore_OfAStoreTwoVersionsBehind_RunsBothStepsInOrder()
    {
        using var host = new WorldHost(checksStoreAccess: false);
        var module = Module(
            versions: [(Ledger, 3)], migrations: [(Ledger, 1, TimesTen), (Ledger, 2, PlusOne)]);
        var world = host.Build([module]);
        module.Stores[0].Write<long>(StoresModule.Column)[0] = 3;
        var saved = SavedWorldState.Of(world);

        world.Restore(saved, SavedAt(world, Ledger, 1));

        // 31 only if both steps ran this way round: 40 the other way, 30 or 4 if one of them was skipped.
        Assert.That(module.Stores[0].Read<long>(StoresModule.Column)[0], Is.EqualTo(31));
    }

    [Test]
    public void Restore_OfAStoreSavedAtANewerVersionThanTheBuilds_IsRefusedNamingBothVersions()
    {
        using var host = new WorldHost();
        var world = host.Build([Module()]);
        var saved = SavedWorldState.Of(world);

        var refused = Assert.Throws<ByteFormatException>(
            () => world.Restore(saved, SavedAt(world, Ledger, 2)));

        Assert.That(
            refused!.Message,
            Does.Contain(Ledger).And.Contain("saved at version 2").And.Contain("at version 1"));
    }

    [Test]
    public void Restore_OfAStoreWithAStepOfItsChainMissing_IsRefusedNamingBothVersions()
    {
        using var host = new WorldHost();
        var module = Module(versions: [(Ledger, 3)], migrations: [(Ledger, 1, TimesTen)]);
        var world = host.Build([module]);
        var saved = SavedWorldState.Of(world);

        var refused = Assert.Throws<ByteFormatException>(
            () => world.Restore(saved, SavedAt(world, Ledger, 1)));

        Assert.That(
            refused!.Message,
            Does.Contain(Ledger).And.Contain("saved at version 1").And.Contain("at version 3")
                .And.Contain("from version 2 to 3"));
    }

    [Test]
    public void Restore_OfAStoreSavedAtAVersionUnderTheFirst_IsRefusedNamingTheStore()
    {
        using var host = new WorldHost();
        var world = host.Build([Module(versions: [(Ledger, 2)], migrations: [(Ledger, 1, TimesTen)])]);
        var saved = SavedWorldState.Of(world);

        var refused = Assert.Throws<ByteFormatException>(
            () => world.Restore(saved, SavedAt(world, Ledger, 0)));

        Assert.That(refused!.Message, Does.Contain(Ledger).And.Contain("saved at version 0"));
    }

    [Test]
    public void Restore_WithMoreVersionsThanTheSaveHoldsStores_IsRefusedNamingBothCounts()
    {
        using var host = new WorldHost();
        var world = host.Build([Module()]);
        var saved = SavedWorldState.Of(world);
        var tooMany = new int[saved.StoreCount + 1];

        var refused = Assert.Throws<ArgumentException>(() => world.Restore(saved, tooMany));

        Assert.That(
            refused!.Message,
            Does.Contain($"{saved.StoreCount} stores").And.Contain($"{tooMany.Length} versions"));
    }

    [Test]
    public void Restore_OfAStoreWhoseStepGivesBackNoTable_IsRefusedNamingTheStoreAndTheStep()
    {
        using var host = new WorldHost();
        var module = Module(versions: [(Ledger, 2)], migrations: [(Ledger, 1, static _ => null!)]);
        var world = host.Build([module]);
        var saved = SavedWorldState.Of(world);

        var refused = Assert.Throws<ByteFormatException>(
            () => world.Restore(saved, SavedAt(world, Ledger, 1)));

        Assert.That(refused!.Message, Does.Contain(Ledger).And.Contain("from version 1 to 2"));
    }

    [Test]
    public void Restore_OfAStoreWhoseStepGivesBackAnotherShape_IsRefusedByTheStoreItself()
    {
        using var host = new WorldHost();
        var module = Module(versions: [(Ledger, 2)], migrations: [(Ledger, 1, TwoColumns)]);
        var world = host.Build([module]);
        var saved = SavedWorldState.Of(world);

        var refused = Assert.Throws<ByteFormatException>(
            () => world.Restore(saved, SavedAt(world, Ledger, 1)));

        Assert.That(refused!.Message, Does.Contain(Ledger));
    }

    private static StoresModule Module(
        (string Store, int Version)[]? versions = null,
        (string Store, int From, StoreMigration Migration)[]? migrations = null) =>
        new(Bank, [Ledger], static _ => [], versions: versions, migrations: migrations);

    // The two steps are deliberately not commutative, so the number a chain leaves behind says which steps
    // ran and in what order.
    private static TableStore TimesTen(TableStore from) => Changed(from, static crates => crates * 10);

    private static TableStore PlusOne(TableStore from) => Changed(from, static crates => crates + 1);

    private static TableStore Changed(TableStore from, Func<long, long> by)
    {
        var crates = from.Write<long>(StoresModule.Column);
        for (var row = 0; row < crates.Length; row++)
        {
            crates[row] = by(crates[row]);
        }

        return from;
    }

    // A step that gives back a table the world's own store cannot be restored from.
    private static TableStore TwoColumns(TableStore from) =>
        new(from.Id, from.RowCount, typeof(long), typeof(long));

    // One version per store of the world, this world's own for every store but the one named, which the save
    // is taken to hold at the version given.
    private static int[] SavedAt(World world, string store, int version)
    {
        var named = new NamespacedId(store);
        var versions = new int[world.StoreCount];
        for (var at = 0; at < versions.Length; at++)
        {
            versions[at] = world.GetStore(at).Id == named ? version : world.StoreVersionAt(at);
        }

        return versions;
    }
}
