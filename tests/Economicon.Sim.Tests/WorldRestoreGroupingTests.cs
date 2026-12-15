// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a world does with a saved world of its own stores whose entities are grouped into other archetypes.
/// A saved state records no archetype layout, only the rows each component holds, so a save of the same
/// components grouped differently is refused naming the stores it parts over rather than loaded into a world
/// that would hold other entities than the saved one did (work/m2-saves, T4).
/// </summary>
public class WorldRestoreGroupingTests
{
    // The saved world had one entity of each single-component archetype; this world has one archetype of both
    // components, whose entities have a row in each. Nothing in the format says so: the two worlds' components
    // are in one table each either way, and only the entity IDs in their rows tell the layouts apart.
    [Test]
    public void Restore_OfAStateWhoseArchetypesThisWorldHasAsOne_IsRefusedNamingBothStores()
    {
        using var host = new WorldHost();
        var saved = SavedOf(host, apart: true);
        using var other = new WorldHost();
        var world = other.Build([new Grouping(apart: false)]);

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(saved));

        Assert.That(
            failure!.Message,
            Does.Contain($"'{Grouping.OxenId}'")
                .And.Contain($"'{Grouping.TonsId}'")
                .And.Contain("components of one archetype of this world"));
    }

    // The other way: the saved world's one archetype had both components, and this world keeps them apart, so
    // the save's single entity would be given a row in each of two archetypes.
    [Test]
    public void Restore_OfAStateWhoseArchetypeThisWorldHasAsTwo_IsRefusedNamingBothStores()
    {
        using var host = new WorldHost();
        var saved = SavedOf(host, apart: false);
        using var other = new WorldHost();
        var world = other.Build([new Grouping(apart: true)]);

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(saved));

        Assert.That(
            failure!.Message,
            Does.Contain($"'{Grouping.OxenId}'")
                .And.Contain($"'{Grouping.TonsId}'")
                .And.Contain("archetypes this world keeps apart"));
    }

    // The checks that find a regrouping must say nothing about a save of the layout it was written under.
    [Test]
    public void Restore_OfAStateOfTheSameArchetypes_LeavesTheWorldTheSavedWorldsEntities()
    {
        using var host = new WorldHost();
        var saved = SavedOf(host, apart: true);
        using var other = new WorldHost();
        var grouping = new Grouping(apart: true);
        var world = other.Build([grouping]);

        world.Restore(saved);

        Assert.That(world.EntityTables.Ids(grouping.Archetypes[0]).Length, Is.EqualTo(1));
    }

    // A world of two components, with one entity in each of its archetypes, and the state it stands at.
    private static SavedWorldState SavedOf(WorldHost host, bool apart)
    {
        var grouping = new Grouping(apart);
        var world = host.Build([grouping]);
        var staged = new StagedSpawn[grouping.Archetypes.Length];
        for (var at = 0; at < staged.Length; at++)
        {
            staged[at] = world.EntityTables.Stage(grouping.Archetypes[at]);
        }

        StructuralChanges.Apply(world, [], staged);
        world.Advance();
        return SavedWorldState.Of(world);
    }

    // A module of the same two components either as one archetype that has both or as two that have one each:
    // the two groupings of the same stores a saved world can have been written under.
    private sealed class Grouping(bool apart) : IModule
    {
        internal const string OxenId = "a:oxen";
        internal const string TonsId = "a:tons";

        public NamespacedId Id { get; } = new("a:grouping");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        internal Archetype[] Archetypes { get; private set; } = [];

        public void Register(ModuleBuilder builder)
        {
            var oxen = builder.AddComponent<long>(new NamespacedId(OxenId));
            var tons = builder.AddComponent<long>(new NamespacedId(TonsId));
            Archetypes = apart
                ? [builder.AddArchetype(oxen), builder.AddArchetype(tons)]
                : [builder.AddArchetype(oxen, tons)];
        }
    }
}
