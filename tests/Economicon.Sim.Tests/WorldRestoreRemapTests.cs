// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// How a world finds the saved world's stores: by the names the saved state carries, not by the places it
/// holds them in. A save numbers its stores as whatever wrote it numbered them, and the ID table it carries
/// is what says which name each number is, so a save of the same stores in another order loads
/// (work/m2-saves, T4).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class WorldRestoreRemapTests
{
    private const int WarmUpRuns = 4;
    private const int MeasuredRuns = 200;

    // A world's own store order is ordinal ID order whatever order the modules registered the stores in
    // (WorldStores.Of sorts them), so a reordering module cannot make two worlds number their stores
    // differently. What a save's numbering has to be remapped from is the save, not the world.
    [Test]
    public void GetStore_OfWorldsWhoseModulesRegisteredTheSameStoresInOppositeOrders_NumbersThemAlike()
    {
        using var host = new WorldHost();
        using var other = new WorldHost();

        var first = host.Build([Registering("a:age", "a:place")]);
        var second = other.Build([Registering("a:place", "a:age")]);

        Assert.That(StoreIdsOf(second), Is.EqualTo(StoreIdsOf(first)));
    }

    // The bug this catches: a restore that pairs the world's stores with the saved world's by place, which
    // reads one store's bytes into another when the save's numbering is not this build's.
    [Test]
    public void Restore_OfAStateWhoseStoresComeInAnotherOrder_LeavesEveryStoresHashTheOneItWasSavedUnder()
    {
        using var host = new WorldHost();
        var saved = SavedCarts(host, out var world);
        using var other = new WorldHost();
        var fresh = other.Build([new CartsModule()]);

        fresh.Restore(saved.Reversed());

        Assert.That(HashesOf(fresh), Is.EqualTo(HashesOf(world)));
    }

    [Test]
    public void Restore_OfAStateNamingAStoreTheWorldHasNot_IsRefusedNamingThatStore()
    {
        using var host = new WorldHost();
        var saved = SavedCarts(host, out var world).WithStoreNamed(0, "a:nothing");

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(saved));

        Assert.That(failure.Message, Does.Contain("'a:nothing'").And.Contain("this world has not"));
    }

    [Test]
    public void Restore_OfAStateWithoutAStoreTheWorldHas_IsRefusedNamingThatStore()
    {
        using var host = new WorldHost();
        var saved = SavedCarts(host, out var world);
        var dropped = world.GetStore(0).Id;

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(saved.Without(0)));

        Assert.That(
            failure.Message, Does.Contain($"'{dropped}'").And.Contain("the saved world has not"));
    }

    // The bug this catches: a remap that takes the last place a store is named at, leaving a store of the
    // world with no bytes of its own and reading another's twice.
    [Test]
    public void Restore_OfAStateNamingOneStoreTwice_IsRefusedNamingThatStore()
    {
        using var host = new WorldHost();
        var saved = SavedCarts(host, out var world);
        var twice = world.GetStore(0).Id;

        var failure = Assert.Throws<ByteFormatException>(
            () => world.Restore(saved.WithStoreNamed(1, twice.ToString())));

        Assert.That(failure.Message, Does.Contain($"'{twice}'").And.Contain("twice"));
    }

    // The bug this catches: a restore that fills the hash trail by place, which leaves the loaded world
    // reporting a state hash made of the right store hashes under the wrong stores' numbers.
    [Test]
    public void Restore_OfAStateWhoseStoresComeInAnotherOrder_LeavesTheStateHashTheSavedWorldsOwn()
    {
        using var host = new WorldHost();
        var saved = SavedCarts(host, out var world);
        using var other = new WorldHost();
        var fresh = other.Build([new CartsModule()]);

        fresh.Restore(saved.Reversed());

        Assert.That(fresh.FinalStateHash(), Is.EqualTo(world.FinalStateHash()));
    }

    // A load allocates a mark per slot of the world for each store whose allocator state it checks, which
    // EntityIdAllocator pays deliberately because a load is not a tick. The remap itself takes nothing: the
    // places are found in an array kept from load to load, so a save in another order costs what the same
    // save in this build's order costs, to the byte.
    [Test]
    public void Restore_OfAStateWhoseStoresComeInAnotherOrderAfterWarmUp_AllocatesWhatAnInOrderLoadDoes()
    {
        using var host = new WorldHost();
        var saved = SavedCarts(host, out _);
        using var other = new WorldHost();
        var fresh = other.Build([new CartsModule()]);
        var inOrder = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => fresh.Restore(saved));
        var reversed = saved.Reversed();

        var remapped = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => fresh.Restore(reversed));

        Assert.That(remapped, Is.EqualTo(inOrder));
    }

    private static RegisteringModule Registering(string first, string second) =>
        new RegisteringModule("a:two", builder =>
        {
            builder.AddComponent<long>(new NamespacedId(first));
            builder.AddComponent<long>(new NamespacedId(second));
        });

    // A world of carts with one entity in it, and the state it stands at, taken before anything else runs.
    private static SavedWorldState SavedCarts(WorldHost host, out World world)
    {
        var carts = new CartsModule();
        world = host.Build([carts]);
        StructuralChanges.Apply(world, [], world.EntityTables.Stage(carts.Cart));
        world.Advance();
        return SavedWorldState.Of(world);
    }

    private static NamespacedId[] StoreIdsOf(World world)
    {
        var ids = new NamespacedId[world.StoreCount];
        for (var at = 0; at < ids.Length; at++)
        {
            ids[at] = world.GetStore(at).Id;
        }

        return ids;
    }

    // Read right after the load and before any tick: a restored store keeps the hash its saved bytes give.
    private static ulong[] HashesOf(World world)
    {
        var hashes = new ulong[world.StoreCount];
        for (var at = 0; at < hashes.Length; at++)
        {
            hashes[at] = world.GetStore(at).Hash();
        }

        return hashes;
    }
}
