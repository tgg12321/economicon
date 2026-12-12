// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a snapshot of a world reads off the world itself (work/m2-snapshots/progress.md, T4): every store
/// listed without a closed hash tick, each store's written-since-its-last-hash mark, whether the entity
/// command buffer is empty, and which system a tick is running.
/// </summary>
public class WorldSnapshotReadsTests
{
    private const string Ledger = "a:ledger";
    private const string Vault = "a:vault";
    private const string Audit = "a:audit";
    private const string EntityIds = "engine:entity-ids";

    [Test]
    public void StoreCount_OfAWorldOfTwoModules_CountsTheirStoresAndTheWorldsOwn()
    {
        using var host = new WorldHost();

        var world = host.Build([new HerdModule(), new LedgerModule("a:bank", Ledger)]);

        // Three components, one table and the world's own store of its entity IDs.
        Assert.That(world.StoreCount, Is.EqualTo(5));
    }

    [Test]
    public void GetStore_ByIndex_ListsEveryStoreOfTheWorldInOrdinalIdOrder()
    {
        using var host = new WorldHost();
        var world = host.Build([new HerdModule(), new LedgerModule("a:bank", Ledger)]);

        var listed = Ids(world);

        Assert.That(listed, Is.EqualTo(new[] { "a:age", Ledger, "a:load", "a:place", EntityIds }));
    }

    // The bug this catches: a snapshot that lists the stores in another order than the hash trail does, so
    // the hash of a loaded world's stores could not be compared with the trail of the run it came from.
    [Test]
    public void GetStore_ByIndex_ListsTheStoresInTheHashTrailsOrder()
    {
        using var host = new WorldHost();
        var world = host.Build([new HerdModule(), new LedgerModule("a:bank", Ledger)]);
        world.Advance();

        var listed = Ids(world);

        Assert.That(world.HashTrail.StoreCount, Is.EqualTo(world.StoreCount));
        Assert.That(
            Enumerable.Range(0, world.HashTrail.StoreCount).Select(at => world.HashTrail[at].Store.ToString()),
            Is.EqualTo(listed));
    }

    // The bug this catches: a world that lists a store a test could not reach by its ID, or lists one twice.
    [Test]
    public void GetStore_ByIndex_GivesTheSameStoreAsItsOwnId()
    {
        using var host = new WorldHost();
        var world = host.Build([new HerdModule(), new LedgerModule("a:bank", Ledger)]);

        var listed = Enumerable.Range(0, world.StoreCount).Select(at => world.GetStore(at)).ToArray();

        Assert.That(listed, Is.EqualTo(listed.Select(store => world.GetStore(store.Id))));
    }

    [TestCase(-1)]
    [TestCase(2)]
    public void GetStore_WithAnIndexTheWorldHasNoStoreAt_Throws(int index)
    {
        using var host = new WorldHost();
        var world = host.Build([new LedgerModule("a:bank", Ledger)]);

        Assert.Throws<ArgumentOutOfRangeException>(() => world.GetStore(index));
    }

    [Test]
    public void WrittenSinceItsLastHash_OfAStoreOfAWorldThatHasRunNoTick_IsTrue()
    {
        using var host = new WorldHost();
        var world = host.Build([new LedgerModule("a:bank", Ledger)]);

        Assert.That(world.GetStore(new NamespacedId(Ledger)).WrittenSinceItsLastHash, Is.True);
    }

    [Test]
    public void WrittenSinceItsLastHash_OfAStoreTheLatestHashTickHashed_IsFalse()
    {
        using var host = new WorldHost();
        var world = host.Build([new LedgerModule("a:bank", Ledger)]);

        world.Advance();

        Assert.That(world.GetStore(new NamespacedId(Ledger)).WrittenSinceItsLastHash, Is.False);
    }

    // The mark is state of its own, and one store's differs from another's: with a hash tick every other
    // tick, the store a system wrote in the tick between two hash ticks is marked and the store nothing
    // wrote is not. A snapshot that did not carry it would hash a loaded world's stores again when the
    // saved world would not have.
    [Test]
    public void WrittenSinceItsLastHash_AfterATickThatIsNoHashTick_IsTrueForTheStoreThatWasWrittenOnly()
    {
        using var host = new WorldHost(checkpointInterval: 2, storeHashInterval: 2, hashesEveryStoreEveryTick: false);
        var world = host.Build([new StoresModule("a:bank", [Ledger, Vault], stores =>
            [StoresModule.System(Audit, tick => stores[0].Write<long>(StoresModule.Column)[0] = tick, writes: [Ledger])])]);

        world.Advance();
        world.Advance();

        Assert.That(world.GetStore(new NamespacedId(Ledger)).WrittenSinceItsLastHash, Is.True);
        Assert.That(world.GetStore(new NamespacedId(Vault)).WrittenSinceItsLastHash, Is.False);
    }

    [Test]
    public void EntityCommandBufferIsEmpty_BetweenTwoTicks_IsTrue()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd, Sowing(herd, static () => { })]);

        world.Advance();

        Assert.That(world.EntityCommandBufferIsEmpty, Is.True);
    }

    // The bug this catches: a read that answers "empty" whatever the buffer holds, which would let a
    // snapshot drop the spawns and removals a tick had recorded and never applied.
    [Test]
    public void EntityCommandBufferIsEmpty_WhileTheSystemThatRecordedASpawnStillRuns_IsFalse()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        bool? seen = null;
        World? world = null;
        world = host.Build([herd, Sowing(herd, () => seen = world!.EntityCommandBufferIsEmpty)]);

        world.Advance();

        Assert.That(seen, Is.False);
    }

    [Test]
    public void RunningSystem_BetweenTwoTicks_IsNoId()
    {
        using var host = new WorldHost();
        var world = host.Build([new LedgerModule("a:bank", Ledger)]);

        world.Advance();

        Assert.That(world.RunningSystem, Is.EqualTo(default(NamespacedId)));
    }

    [Test]
    public void RunningSystem_WhileASystemRuns_IsThatSystemsId()
    {
        using var host = new WorldHost();
        var seen = default(NamespacedId);
        World? world = null;
        world = host.Build([new StoresModule("a:bank", [Ledger], _ =>
            [StoresModule.System(Audit, _ => seen = world!.RunningSystem)])]);

        world.Advance();

        Assert.That(seen, Is.EqualTo(new NamespacedId(Audit)));
    }

    private static string[] Ids(World world) =>
        [.. Enumerable.Range(0, world.StoreCount).Select(at => world.GetStore(at).Id.ToString())];

    /// <summary>
    /// A module whose one system records the spawn of a tree and then does <paramref name="act"/>, which is
    /// where the entity command buffer is not empty.
    /// </summary>
    private static SystemsModule Sowing(HerdModule herd, Action act) =>
        new("b:sower", [new SystemDeclaration(
            new NamespacedId("b:sow"),
            SystemPhase.Update,
            new ContextSystem((in SystemContext context) =>
            {
                context.Spawn(herd.Trees);
                act();
            }))
        {
            Writes = [HerdModule.PlaceId, HerdModule.AgeId],
        }]);
}
