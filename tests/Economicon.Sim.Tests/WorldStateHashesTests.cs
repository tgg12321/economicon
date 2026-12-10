// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.IO.Hashing;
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

    /// <summary>
    /// What a scenario whose tick advances several worlds reports about their state: the worlds' own final
    /// state hashes, each under the seed of the world it came from, folded into one number the way a world
    /// folds its stores' hashes. Two worlds of one shape and two seeds leave two different hashes, so the
    /// fold says which world each came from.
    /// </summary>
    [Test]
    public void Over_SeveralWorlds_GivesEachWorldsFinalStateHashUnderItsSeed_FoldedInThatOrder()
    {
        using var host = new WorldHost(seed: 1);
        using var otherHost = new WorldHost(seed: 2);
        var world = host.Build([Bank()]);
        var other = otherHost.Build([Bank()]);
        world.Advance();
        other.Advance();
        other.Advance();

        var hashes = WorldStateHashes.Over([world, other]);

        Assert.That(hashes.Stores, Is.EqualTo(new[]
        {
            new ScenarioStoreHash("world seed 1", world.FinalStateHash()),
            new ScenarioStoreHash("world seed 2", other.FinalStateHash()),
        }));
        Assert.That(hashes.Final, Is.EqualTo(FoldOf(world.FinalStateHash(), other.FinalStateHash())));
    }

    [Test]
    public void Over_AWorldThatHasClosedNoHashTick_FailsSayingSo()
    {
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var world = host.Build([Bank()]);
        var other = otherHost.Build([Bank()]);
        world.Advance();

        var failure = Assert.Throws<InvalidOperationException>(() => WorldStateHashes.Over([world, other]));

        Assert.That(failure.Message, Does.Contain("no hash tick"));
    }

    [Test]
    public void Over_NoWorldAtAll_FailsSayingSo()
    {
        var failure = Assert.Throws<ArgumentException>(() => WorldStateHashes.Over([]));

        Assert.That(failure.Message, Does.Contain("no world"));
    }

    // xxHash3, by the package itself, of the hashes given as eight little-endian bytes each and in the order
    // given: the rule a world folds its own stores' hashes by, worked out here and not by the code under test.
    private static ulong FoldOf(params ReadOnlySpan<ulong> hashes)
    {
        var bytes = new byte[hashes.Length * sizeof(ulong)];
        for (var hash = 0; hash < hashes.Length; hash++)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(hash * sizeof(ulong)), hashes[hash]);
        }

        return XxHash3.HashToUInt64(bytes);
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
