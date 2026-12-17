// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A publication of the entities that have a given set of components: each row carries its own entity, the
/// rows are in ascending entity order within each archetype and the archetypes in the one order the world
/// visits its tables in, and the values of the tick before follow each entity rather than each row, because
/// a spawn or a removal moves every row after it (design section 4.2, section 4.3).
/// </summary>
public class WorldEntityPublicationTests
{
    private const int Buffers = PublicationHandover<PublishedPlace>.MinimumBufferCount;
    private const int Rows = 8;

    [Test]
    public void Advance_WithAViewSubscribedToTheCaravans_HandsItEachEntityInArchetypeThenEntityOrder()
    {
        using var host = new WorldHost();
        var caravans = new CaravansModule();
        var world = host.Build([caravans]);

        // The carts are spawned first, so their entity IDs are the lower ones: the wagons come first all the
        // same, because their table is the one the world visits first.
        var carts = Spawn(world, caravans.Carts, 2);
        var wagons = Spawn(world, caravans.Wagons, 3);
        var handover = Subscribed(world, CaravansModule.Places, previousValues: true);

        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(Entities(taken.Rows), Is.EqualTo(wagons.Concat(carts)));
        Assert.That(EastOf(taken.Rows), Is.EqualTo(EastExpected(tick: 0, wagons.Concat(carts))));
    }

    [Test]
    public void Advance_WithAPublicationOfEveryComponent_CopiesOnlyTheArchetypeThatHasThemAll()
    {
        using var host = new WorldHost();
        var caravans = new CaravansModule();
        var world = host.Build([caravans]);
        _ = Spawn(world, caravans.Carts, 2);
        var wagons = Spawn(world, caravans.Wagons, 3);
        var handover = Subscribed(world, CaravansModule.Loads, previousValues: false);

        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(Entities(taken.Rows), Is.EqualTo(wagons));
        Assert.That(
            CratesOf(taken.Rows),
            Is.EqualTo(wagons.Select(wagon => (float)CaravansModule.CratesOn(tick: 0, wagon))));
    }

    /// <summary>
    /// The same for a publication of entities, whose copy builds up the entity of every row beside the
    /// columns: a tick whose writer threw leaves none of it behind, so the tick a restored world runs over
    /// hands over every entity once (work/m4-publication/progress.md, T9). The bug it catches: the entities
    /// of the failed tick counted again, which fails the hand-over for naming twice the rows it copies.
    /// </summary>
    [Test]
    public void Advance_AfterATickWhoseWriterThrew_StillPublishesEveryEntityTheNextTick()
    {
        using var host = new WorldHost();
        var caravans = new CaravansModule();
        var world = host.Build([caravans]);
        var carts = Spawn(world, caravans.Carts, 3);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows, previousValues: true);

        // The entities of the carts' table are copied first and the first of its columns next, so the second
        // call is the one that leaves a column part-copied behind it.
        world.Subscribe(
            CaravansModule.Places,
            new Publication<PublishedPlace>(handover, new RefusingPlaceWriter(refusesCall: 2)));
        var beforeTheFailure = SavedWorldState.SnapshotOf(world);

        Assert.Throws<NotSupportedException>(world.Advance);
        world.Restore(beforeTheFailure);
        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(taken.Tick, Is.EqualTo(0));
        Assert.That(Entities(taken.Rows), Is.EqualTo(carts));
        Assert.That(EastOf(taken.Rows), Is.EqualTo(EastExpected(tick: 0, carts)));

        // The failed tick handed nothing over, so this is still the first publication of the subscription:
        // every entity blends from its own value.
        Assert.That(EastOf(taken.Previous), Is.EqualTo(EastExpected(tick: 0, carts)));
    }

    [Test]
    public void Publish_OfASecondTick_HandsEveryEntityItsOwnValueFromTheTickBefore()
    {
        using var host = new WorldHost();
        var caravans = new CaravansModule();
        var world = host.Build([caravans]);
        var moved = Spawn(world, caravans.Carts, 3);
        var handover = Subscribed(world, CaravansModule.Places, previousValues: true);

        world.Advance();
        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That((taken.Tick, taken.PreviousTick), Is.EqualTo((1L, 0L)));
        Assert.That(EastOf(taken.Rows), Is.EqualTo(EastExpected(tick: 1, moved)));
        Assert.That(EastOf(taken.Previous), Is.EqualTo(EastExpected(tick: 0, moved)));
    }

    [Test]
    public void Publish_OfATickThatSpawned_HandsTheNewEntityItsOwnValuesAsThePreviousOnes()
    {
        using var host = new WorldHost();
        var caravans = new CaravansModule();
        var world = host.Build([caravans]);
        var first = Spawn(world, caravans.Carts, 2);
        var handover = Subscribed(world, CaravansModule.Places, previousValues: true);
        world.Advance();

        // Spawned between the two ticks, and on a row before the two already there: every row after it moves.
        var late = Spawn(world, caravans.Wagons, 1);
        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        var entities = late.Concat(first).ToArray();
        Assert.That(Entities(taken.Rows), Is.EqualTo(entities));
        Assert.That(EastOf(taken.Rows), Is.EqualTo(EastExpected(tick: 1, entities)));

        // The entities already there blend from where they were on tick 0; the new one from where it is, so
        // a frame drawing it does not slide in from somewhere it never was.
        Assert.That(
            EastOf(taken.Previous),
            Is.EqualTo(EastExpected(tick: 1, late).Concat(EastExpected(tick: 0, first))));
    }

    [Test]
    public void Publish_OfATickThatRemoved_LeavesTheRemovedEntityOut()
    {
        using var host = new WorldHost();
        var caravans = new CaravansModule();
        var world = host.Build([caravans]);
        var carts = Spawn(world, caravans.Carts, 3);
        var handover = Subscribed(world, CaravansModule.Places, previousValues: true);
        world.Advance();

        Remove(world, carts[1]);
        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        var left = new[] { carts[0], carts[2] };
        Assert.That(Entities(taken.Rows), Is.EqualTo(left));

        // The row the removed cart had is the last cart's now, and it blends from where that cart was.
        Assert.That(EastOf(taken.Previous), Is.EqualTo(EastExpected(tick: 0, left)));
    }

    [Test]
    public void TryTake_OfATickAfterSkippedTicks_GivesEveryEntityTheLastTicksValuesAsThePreviousOnes()
    {
        using var host = new WorldHost();
        var caravans = new CaravansModule();
        var world = host.Build([caravans]);
        var carts = Spawn(world, caravans.Carts, 3);
        var handover = Subscribed(world, CaravansModule.Places, previousValues: true);
        for (var tick = 0; tick <= 7; tick++)
        {
            world.Advance();
        }

        Assert.That(handover.TryTake(out var seventh), Is.True);
        Assert.That(seventh.Tick, Is.EqualTo(7));
        handover.Release();
        for (var tick = 8; tick <= 10; tick++)
        {
            world.Advance();
        }

        Assert.That(handover.TryTake(out var tenth), Is.True);
        Assert.That((tenth.Tick, tenth.PreviousTick), Is.EqualTo((10L, 9L)));

        // The sim keeps each entity's last value, so the reader blends across the one tick before it and not
        // across the two it skipped.
        Assert.That(EastOf(tenth.Previous), Is.EqualTo(EastExpected(tick: 9, carts)));
    }

    [Test]
    public void Advance_WithMoreEntitiesThanTheReadersBuffersHold_FailsNamingThePublicationAndTheCounts()
    {
        using var host = new WorldHost();
        var caravans = new CaravansModule();
        var world = host.Build([caravans]);
        _ = Spawn(world, caravans.Carts, 3);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, rowCapacity: 2, previousValues: true);
        world.Subscribe(
            CaravansModule.Places, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));

        var refusal = Assert.Throws<InvalidOperationException>(() => world.Advance());

        Assert.That(
            refusal!.Message,
            Does.Contain(CaravansModule.Places.ToString()).And.Contain("3").And.Contain("2"));
        Assert.That(handover.TryTake(out _), Is.False, "nothing half-copied was handed over");
    }

    [Test]
    public void Advance_WhenAPublicationCopiesAComponentItDidNotDeclare_FailsNamingThePublicationAndTheComponent()
    {
        using var host = new WorldHost();
        var caravans = new CaravansModule();

        // Declares the north but copies the east: a publication's declared reads are checked the way a
        // system's are, component or store.
        var watcher = new ViewingModule("caravans:watcher", Watched, [], [CaravansModule.NorthId])
        {
            Components = [CaravansModule.EastId],
        };
        var world = host.Build([caravans, watcher]);
        _ = Spawn(world, caravans.Carts, 2);
        world.Subscribe(
            Watched,
            new Publication<PublishedPlace>(
                new PublicationHandover<PublishedPlace>(Buffers, Rows), new PublishedPlaceWriter()));

        var refusal = Assert.Throws<StoreAccessException>(() => world.Advance());

        Assert.That(
            refusal!.Message,
            Does.Contain(Watched.ToString()).And.Contain(CaravansModule.EastId.ToString()));
    }

    [Test]
    public void Build_WithAPublicationOfAComponentNoModuleRegistered_FailsNamingThePublicationAndTheComponent()
    {
        using var host = new WorldHost();
        var missing = new NamespacedId("caravans:oxen");

        var refusal = Assert.Throws<WorldLoadException>(() => host.Build(
            [new CaravansModule(), Watching([missing])]));

        Assert.That(refusal!.Message, Does.Contain(Watched.ToString()).And.Contain(missing.ToString()));
    }

    [Test]
    public void Build_WithAPublicationOfAComponentOfSeveralValues_FailsNamingTheComponentAndItsFields()
    {
        using var host = new WorldHost();

        // A place is two whole numbers in one component, so no column of it is one span of values.
        var refusal = Assert.Throws<WorldLoadException>(() => host.Build(
            [new HerdModule(), Watching([HerdModule.PlaceId])]));

        Assert.That(
            refusal!.Message, Does.Contain(HerdModule.PlaceId.ToString()).And.Contain(Watched.ToString()));
    }

    [Test]
    public void Build_WithAPublicationOfBothStoreColumnsAndComponents_FailsNamingThePublication()
    {
        using var host = new WorldHost();

        var refusal = Assert.Throws<WorldLoadException>(() => host.Build(
            [
                new CaravansModule(),
                new PlacesModule(),
                new ViewingModule(
                    "caravans:watcher",
                    Watched,
                    [new PublishedColumn(PlacesModule.Towns, PlacesModule.EastColumn)],
                    [CaravansModule.EastId, PlacesModule.Towns])
                {
                    Components = [CaravansModule.EastId],
                },
            ]));

        Assert.That(refusal!.Message, Does.Contain(Watched.ToString()));
    }

    private static NamespacedId Watched => new("caravans:watched");

    // A module whose one publication copies the components a test names, and declares them as reads.
    private static ViewingModule Watching(NamespacedId[] components) =>
        new("caravans:watcher", Watched, [], components) { Components = components };

    private static EntityId[] Spawn(World world, Archetype archetype, int count)
    {
        var staged = new StagedSpawn[count];
        for (var i = 0; i < count; i++)
        {
            staged[i] = world.EntityTables.Stage(archetype);
        }

        return StructuralChanges.Apply(world, [], staged);
    }

    private static void Remove(World world, EntityId entity) =>
        StructuralChanges.Apply(world, [entity]);

    private static PublicationHandover<PublishedPlace> Subscribed(
        World world, NamespacedId publication, bool previousValues)
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows, previousValues);
        world.Subscribe(publication, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));
        return handover;
    }

    private static EntityId[] Entities(ReadOnlySpan<PublishedPlace> rows)
    {
        var entities = new EntityId[rows.Length];
        for (var row = 0; row < entities.Length; row++)
        {
            entities[row] = rows[row].Entity;
        }

        return entities;
    }

    private static float[] EastOf(ReadOnlySpan<PublishedPlace> rows)
    {
        var east = new float[rows.Length];
        for (var row = 0; row < east.Length; row++)
        {
            east[row] = rows[row].East;
        }

        return east;
    }

    private static float[] CratesOf(ReadOnlySpan<PublishedPlace> rows)
    {
        var crates = new float[rows.Length];
        for (var row = 0; row < crates.Length; row++)
        {
            crates[row] = rows[row].People;
        }

        return crates;
    }

    private static IEnumerable<float> EastExpected(long tick, IEnumerable<EntityId> entities) =>
        entities.Select(entity => (float)CaravansModule.EastOn(tick, entity));
}
