// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The store versions a save records (design section 6): the head carries every store at the version its
/// module declared it at, a load hands those versions to the world so a store saved behind the build runs
/// its module's migration, and a head whose store list is not the saved world's is refused.
/// </summary>
public class SaveStoreVersionTests
{
    /// <summary>What the migration of these tests writes into every row, which no world starts at.</summary>
    private const long Migrated = 5;

    private static readonly NamespacedId Gone = new("z:gone");

    // The versions a save records come from the modules, not from the writer: a store a module put at
    // version 2 is written as version 2 while every other store stays at 1. The bug this catches is a
    // writer that records one version for the whole file, which would migrate the wrong stores on load.
    [Test]
    public void AllOf_TheStoresOfAWorld_GivesEachAtTheVersionItsModuleDeclared()
    {
        using var host = new SnapshotHost();
        var world = host.Build([new VersionedLedgerModule(version: 2)]);

        var stores = SavedStoreVersion.AllOf(world);

        Assert.Multiple(() =>
        {
            Assert.That(stores, Has.Length.EqualTo(world.StoreCount));
            Assert.That(
                stores.Select(store => store.Id),
                Is.EqualTo(Enumerable.Range(0, world.StoreCount).Select(at => world.GetStore(at).Id)),
                "in the world's own store order, so a version is matched to its store by position");
            Assert.That(
                stores.Single(store => store.Id == VersionedLedgerModule.LedgerId).Version, Is.EqualTo(2));
            Assert.That(
                stores.Where(store => store.Id != VersionedLedgerModule.LedgerId).Select(store => store.Version),
                Is.All.EqualTo(1),
                "a store no module gave a version is at the first version");
        });
    }

    // A save written before the module moved its store on loads into the newer build through the step that
    // module registered, which is what a save outliving an update means. The bug this catches is a load that
    // ignores the head's versions and writes the old bytes straight into the newer store.
    [Test]
    public void Load_OfASaveWhoseStoreIsAVersionBehind_RunsTheModulesMigration()
    {
        using var wrote = new SnapshotHost();
        var saved = wrote.Build([new VersionedLedgerModule()]);
        var bytes = Saves.BytesOf(
            WorldSnapshot.Of(saved), SavedStoreVersion.AllOf(saved), session: null);
        using var loads = new SnapshotHost(checksStoreAccess: false);
        var newer = new VersionedLedgerModule(version: 2, broughtUpFromVersion1: FilledWithMigrated);
        var into = loads.Build([newer]);
        using var from = new MemoryStream(bytes, writable: false);

        var loaded = SaveReader.Load(from, into, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(
                newer.Ledger.Read<long>(VersionedLedgerModule.Column).ToArray(),
                Is.All.EqualTo(Migrated),
                "the migrated store holds the values the step defines");
            Assert.That(
                loaded.Metadata.Stores,
                Does.Contain(new SavedStoreVersion(VersionedLedgerModule.LedgerId, 1)),
                "the head still says what version the save was written at");
        });
    }

    // A save whose head names other stores than the world it holds cannot be loaded: the versions are
    // matched to the stores by position, so a head and a snapshot that disagree would run one store's
    // migration over another store's bytes. The bug this catches is a load that trusts the head's order.
    [Test]
    public void Load_OfASaveWhoseHeadNamesAnotherStore_IsRefusedNamingBothStores()
    {
        using var wrote = new SnapshotHost();
        var saved = wrote.Build([new VersionedLedgerModule()]);
        var stores = SavedStoreVersion.AllOf(saved);
        var first = stores[0].Id;
        stores[0] = stores[0] with { Id = Gone };
        var bytes = Saves.BytesOf(WorldSnapshot.Of(saved), stores, session: null);
        using var loads = new SnapshotHost();
        var into = loads.Build([new VersionedLedgerModule()]);
        using var from = new MemoryStream(bytes, writable: false);

        var refused = Assert.Throws<ByteFormatException>(() => SaveReader.Load(from, into, Saves.Limits));

        Assert.That(refused.Message, Does.Contain(Gone.ToString()).And.Contains(first.ToString()));
    }

    [Test]
    public void Load_OfASaveWhoseHeadNamesFewerStoresThanItHolds_IsRefusedNamingBothCounts()
    {
        using var wrote = new SnapshotHost();
        var saved = wrote.Build([new VersionedLedgerModule()]);
        var tooFew = SavedStoreVersion.AllOf(saved)[..^1];
        var bytes = Saves.BytesOf(WorldSnapshot.Of(saved), tooFew, session: null);
        using var loads = new SnapshotHost();
        var into = loads.Build([new VersionedLedgerModule()]);
        using var from = new MemoryStream(bytes, writable: false);

        var refused = Assert.Throws<ByteFormatException>(() => SaveReader.Load(from, into, Saves.Limits));

        Assert.That(
            refused.Message,
            Does.Contain($"{tooFew.Length} stores").And.Contains($"{saved.StoreCount} stores"));
    }

    // A step that defines the column the newer version of the store holds, rather than changing what the
    // save held: the world it loads into cannot be written to before the load, so a value no world starts at
    // shows that the step ran.
    private static TableStore FilledWithMigrated(TableStore from)
    {
        var rows = from.Write<long>(VersionedLedgerModule.Column);
        for (var row = 0; row < rows.Length; row++)
        {
            rows[row] = Migrated;
        }

        return from;
    }
}
