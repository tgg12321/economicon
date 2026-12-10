// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a benchmark scenario hands its report when it ran a world, about the world's state: the final state
/// hash and every store's hash at the latest hash tick, under the store's ID and in the trail's order.
/// </summary>
public class WorldStateHashesTests
{
    private const string Ledger = "a:ledger";
    private const string Vault = "a:vault";

    /// <summary>
    /// The trail keeps two hash ticks and the world runs three, so the hashes handed over are the newest
    /// tick's and not the first the trail holds; and the vault is registered first, so their order is the
    /// IDs' and not the module's.
    /// </summary>
    [Test]
    public void Of_AWorldThatHasRun_GivesItsFinalStateHashAndEveryStoresLatestHashInIdOrder()
    {
        using var host = new WorldHost(hashTicks: 2);
        var world = host.Build([Bank()]);
        world.Advance();
        world.Advance();
        world.Advance();

        var hashes = WorldStateHashes.Of(world);

        Assert.That(hashes.Final, Is.EqualTo(world.FinalStateHash()));
        Assert.That(hashes.Stores, Is.EqualTo(new[]
        {
            new ScenarioStoreHash(Ledger, HashOfATableWhoseFirstValueIs(3)),
            new ScenarioStoreHash(Vault, HashOfATableWhoseFirstValueIs(0)),
            new ScenarioStoreHash(NoEntities.StoreId.ToString(), NoEntities.Hash()),
        }));
    }

    [Test]
    public void Of_AWorldWithNoModules_GivesItsFinalStateHashAndItsEntityIdStoresHashAlone()
    {
        using var host = new WorldHost();
        var world = host.Build([]);
        world.Advance();

        var hashes = WorldStateHashes.Of(world);

        Assert.That(hashes.Final, Is.EqualTo(world.FinalStateHash()));
        Assert.That(hashes.Stores, Is.EqualTo(new[] { new ScenarioStoreHash(NoEntities.StoreId.ToString(), NoEntities.Hash()) }));
    }

    [Test]
    public void Of_AWorldThatHasClosedNoHashTick_FailsSayingSo()
    {
        using var host = new WorldHost();
        var world = host.Build([Bank()]);

        var failure = Assert.Throws<InvalidOperationException>(() => WorldStateHashes.Of(world));

        Assert.That(failure.Message, Does.Contain("no hash tick"));
    }

    // A bank whose vault is registered before its ledger, and whose one system writes the number of ticks
    // run into the ledger; the vault is never written.
    private static StoresModule Bank() =>
        new("a:bank", [Vault, Ledger], static made =>
        [
            StoresModule.System(
                "a:posting", tick => made[1].Write<long>(StoresModule.Column)[0] = tick + 1, writes: [Ledger]),
        ]);

    // The hash a store of the bank has when its first value is the one given and the rest are zero: of a
    // table built for the comparison, so no hash is copied into the test from the code it tests.
    private static ulong HashOfATableWhoseFirstValueIs(long value)
    {
        var table = new TableStore(new NamespacedId("x:fresh"), StoresModule.Rows, typeof(long));
        table.Write<long>(StoresModule.Column)[0] = value;
        return table.Hash();
    }
}
