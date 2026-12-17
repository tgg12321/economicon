// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a world does with a saved state whose stores disagree with each other: each store's bytes are a form
/// its own store reads, and together they are not a world any run stood in. Such a state is refused naming
/// the store it parts over, before any store has taken its bytes (work/m2-saves, T6).
/// </summary>
public class WorldRestoreDisagreeingStoresTests
{
    // Every component of an archetype holds a row for each of its entities, so a state whose one component
    // holds two rows where the other holds one is of no world. The bug this catches is a load that takes it
    // and leaves an archetype whose components are of different lengths, where the shorter one's row for the
    // last entity is whatever the memory beside it held.
    [Test]
    public void Restore_OfAStateWhoseComponentsOfOneArchetypeHoldOtherRowCounts_IsRefusedNamingBothStores()
    {
        using var host = new WorldHost();
        using var fewer = new WorldHost();
        var crafted = SavedOf(host, entities: 2).WithTheStoreOf(Paired.TonsId, SavedOf(fewer, entities: 1));
        using var other = new WorldHost();
        var paired = new Paired();
        var world = other.Build([paired]);

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(crafted));

        Assert.Multiple(() =>
        {
            Assert.That(
                failure!.Message,
                Does.Contain($"'{Paired.OxenId}'").And.Contain($"'{Paired.TonsId}'").And.Contain("no row"));
            Assert.That(
                world.EntityTables.Ids(paired.Archetype).Length,
                Is.Zero,
                "the entities of the world the restore was refused for");
        });
    }

    // The rows of an archetype are of entities the world's ID allocator handed out and has not taken back, and
    // nothing in the format ties the two together. The bug this catches is a load that takes a state whose
    // allocator counts a slot free that the rows still hold: the loaded world hands that ID out again and then
    // holds two entities under it (work/m2-snapshots/progress.md, T6 follow-up).
    [Test]
    public void Restore_OfAStateWhoseFreeSlotStillHoldsRows_IsRefusedNamingTheStoreAndTheEntity()
    {
        using var host = new WorldHost();
        using var withOneTakenBack = new WorldHost();
        var crafted = SavedOf(host, entities: 2)
            .WithTheStoreOf(EntityIdStore.StoreId, SavedWithTheSecondEntityTakenBack(withOneTakenBack));
        using var other = new WorldHost();
        var paired = new Paired();
        var world = other.Build([paired]);

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(crafted));

        Assert.Multiple(() =>
        {
            Assert.That(
                failure!.Message,
                Does.Contain($"'{Paired.OxenId}'").And.Contain("1#1").And.Contain(EntityIdStore.StoreId));
            Assert.That(
                world.EntityTables.Ids(paired.Archetype).Length,
                Is.Zero,
                "the entities of the world the restore was refused for");
        });
    }

    // A state of the same world, which the checks above must say nothing about.
    [Test]
    public void Restore_OfAStateWhoseStoresAgree_LeavesTheWorldTheSavedWorldsEntities()
    {
        using var host = new WorldHost();
        var saved = SavedOf(host, entities: 2);
        using var other = new WorldHost();
        var paired = new Paired();
        var world = other.Build([paired]);

        world.Restore(saved);

        Assert.That(world.EntityTables.Ids(paired.Archetype).Length, Is.EqualTo(2));
    }

    // A world of one archetype of two components holding as many entities as asked for, and the state it
    // stands at.
    private static SavedWorldState SavedOf(WorldHost host, int entities)
    {
        var paired = new Paired();
        var world = host.Build([paired]);
        _ = Spawned(world, paired, entities);
        world.Advance();
        return SavedWorldState.Of(world);
    }

    // The state of such a world of two entities whose second entity was taken back, so its allocator holds
    // that entity's slot among its free ones.
    private static SavedWorldState SavedWithTheSecondEntityTakenBack(WorldHost host)
    {
        var paired = new Paired();
        var world = host.Build([paired]);
        var ids = Spawned(world, paired, 2);
        _ = StructuralChanges.Apply(world, [ids[1]]);
        world.Advance();
        return SavedWorldState.Of(world);
    }

    private static EntityId[] Spawned(World world, Paired paired, int entities)
    {
        var staged = new StagedSpawn[entities];
        for (var at = 0; at < staged.Length; at++)
        {
            staged[at] = world.EntityTables.Stage(paired.Archetype);
        }

        return StructuralChanges.Apply(world, [], staged);
    }

    // A module of one archetype of two components: the smallest world whose stores can disagree with each
    // other over the entities it holds.
    private sealed class Paired : IModule
    {
        internal const string OxenId = "a:oxen";
        internal const string TonsId = "a:tons";

        public NamespacedId Id { get; } = new("a:paired");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        // Registered when a world of this module is built, which every test here does before it reads this.
        private Archetype? _registered;

        internal Archetype Archetype =>
            _registered ?? throw new InvalidOperationException("no world of this module has been built");

        public void Register(ModuleBuilder builder)
        {
            var oxen = builder.AddComponent<long>(new NamespacedId(OxenId));
            var tons = builder.AddComponent<long>(new NamespacedId(TonsId));
            _registered = builder.AddArchetype(oxen, tons);
        }
    }
}
