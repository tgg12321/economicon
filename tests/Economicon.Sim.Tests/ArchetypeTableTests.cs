// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Entities that have the same components live in one archetype table, one dense column per component, its
/// rows in ascending entity ID order however spawns and removals arrive (design section 4.3). A value is
/// reached by the entity's ID through the component a module was handed.
/// </summary>
public class ArchetypeTableTests
{
    private static readonly int[] SlotsFreedLastFirstThenANewOne = [2, 0, 4];
    private static readonly long[] AgesOfYoungAndOldInIdOrder = [2, 20, 1, 40, 3];
    private static readonly int[] SlotsOfTheBatchsSpawns = [4, 1, 6];
    private static readonly long[] AgesAfterTheBatchInIdOrder = [10, 99, 30, 40, 60, 98];

    [Test]
    public void Apply_OfSpawnsIntoThreeArchetypes_GivesEveryComponentValueBackByEntityId()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var tables = world.EntityTables;

        var stone = tables.Stage(herd.Stones);
        herd.Place.Stage(stone, new Place(1, 2));
        var tree = tables.Stage(herd.Trees);
        herd.Place.Stage(tree, new Place(3, 4));
        herd.Age.Stage(tree, 80);
        var mule = tables.Stage(herd.Mules);
        herd.Place.Stage(mule, new Place(5, 6));
        herd.Age.Stage(mule, 7);
        herd.Load.Stage(mule, new Load(Tons: 2, Crates: 9, Hold: 1));
        var otherMule = tables.Stage(herd.Mules);
        herd.Place.Stage(otherMule, new Place(-5, -6));
        herd.Age.Stage(otherMule, 11);
        herd.Load.Stage(otherMule, new Load(Tons: 3, Crates: 0, Hold: 4));
        var ids = StructuralChanges.Apply(world, [], stone, tree, mule, otherMule);

        Assert.Multiple(() =>
        {
            Assert.That(herd.Place.Read(ids[0]), Is.EqualTo(new Place(1, 2)));
            Assert.That(herd.Place.Read(ids[1]), Is.EqualTo(new Place(3, 4)));
            Assert.That(herd.Age.Read(ids[1]), Is.EqualTo(80));
            Assert.That(herd.Place.Read(ids[2]), Is.EqualTo(new Place(5, 6)));
            Assert.That(herd.Age.Read(ids[2]), Is.EqualTo(7));
            Assert.That(herd.Load.Read(ids[2]), Is.EqualTo(new Load(2, 9, 1)));
            Assert.That(herd.Place.Read(ids[3]), Is.EqualTo(new Place(-5, -6)));
            Assert.That(herd.Age.Read(ids[3]), Is.EqualTo(11));
            Assert.That(herd.Load.Read(ids[3]), Is.EqualTo(new Load(3, 0, 4)));
            Assert.That(tables.Ids(herd.Stones).ToArray(), Is.EqualTo(new[] { ids[0] }));
            Assert.That(tables.Ids(herd.Trees).ToArray(), Is.EqualTo(new[] { ids[1] }));
            Assert.That(tables.Ids(herd.Mules).ToArray(), Is.EqualTo(new[] { ids[2], ids[3] }));
        });
    }

    [Test]
    public void Write_OfALiveEntitysValue_IsWhatItsNextReadGives()
    {
        // Not checked: the test writes the values itself, between two ticks, as no system of a world does.
        using var host = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var ids = StructuralChanges.Apply(world, [], world.EntityTables.Stage(herd.Trees), world.EntityTables.Stage(herd.Trees));

        herd.Age.Write(ids[1]) = 300;

        Assert.That(herd.Age.Read(ids[1]), Is.EqualTo(300));
        Assert.That(herd.Age.Read(ids[0]), Is.Zero);
    }

    // The bug this catches: a staged row handed out again with the last spawn's values still in it, so an
    // entity spawned without a value starts with another entity's.
    [Test]
    public void Apply_OfASpawnGivenNoValueForAComponent_StartsItAtZeroWhateverWasStagedBefore()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var first = world.EntityTables.Stage(herd.Trees);
        herd.Age.Stage(first, 80);
        herd.Place.Stage(first, new Place(3, 4));
        StructuralChanges.Apply(world, [], first);

        var ids = StructuralChanges.Apply(world, [], world.EntityTables.Stage(herd.Trees));

        Assert.That(herd.Age.Read(ids[0]), Is.Zero);
        Assert.That(herd.Place.Read(ids[0]), Is.EqualTo(default(Place)));
    }

    [Test]
    public void Apply_OfARemoval_LeavesEveryOtherEntityOfTheTableItsOwnValues()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var ids = SpawnTrees(world, herd, ages: [10, 20, 30, 40, 50]);

        StructuralChanges.Apply(world, [ids[3], ids[0]]);

        Assert.That(world.EntityTables.Ids(herd.Trees).ToArray(), Is.EqualTo(new[] { ids[1], ids[2], ids[4] }));
        Assert.That(herd.Age.Read(ids[1]), Is.EqualTo(20));
        Assert.That(herd.Age.Read(ids[2]), Is.EqualTo(30));
        Assert.That(herd.Age.Read(ids[4]), Is.EqualTo(50));
        Assert.That(herd.Place.Read(ids[4]), Is.EqualTo(new Place(50, -50)));
    }

    // The allocator hands out the slot freed last, so a new entity's ID usually sorts before rows the table
    // already has. The rows stay in ascending ID order all the same, and every value stays with its entity.
    [Test]
    public void Apply_OfASpawnOnALowReusedSlot_PutsItsRowBeforeTheOlderEntitiesOnHigherSlots()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var old = SpawnTrees(world, herd, ages: [10, 20, 30, 40]);
        StructuralChanges.Apply(world, [old[0], old[2]]);

        var young = SpawnTrees(world, herd, ages: [1, 2, 3]);

        // Slot 2 was freed last, so it is handed out first, then slot 0, then a slot never used.
        Assert.That(young.Select(id => id.Slot), Is.EqualTo(SlotsFreedLastFirstThenANewOne));
        Assert.That(
            world.EntityTables.Ids(herd.Trees).ToArray(),
            Is.EqualTo(new[] { young[1], old[1], young[0], old[3], young[2] }));
        Assert.That(
            new[] { young[1], old[1], young[0], old[3], young[2] }.Select(id => herd.Age.Read(id)),
            Is.EqualTo(AgesOfYoungAndOldInIdOrder));
    }

    // One batch with everything in it: a spawn that takes the slot a removal of the same batch freed, in the
    // removed entity's own table and in another one, beside rows that only shift.
    [Test]
    public void Apply_OfRemovalsAndSpawnsInOneBatch_KeepsEveryTableInIdOrderWithEveryValueOnItsEntity()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var trees = SpawnTrees(world, herd, ages: [10, 20, 30, 40, 50, 60]);
        var tables = world.EntityTables;
        var stone = tables.Stage(herd.Stones);
        herd.Place.Stage(stone, new Place(7, 7));
        var tree = tables.Stage(herd.Trees);
        herd.Age.Stage(tree, 99);
        var lateTree = tables.Stage(herd.Trees);
        herd.Age.Stage(lateTree, 98);

        // Slot 4 is freed last and goes to the stone, slot 1 to a tree, and the third spawn gets a new slot.
        var spawned = StructuralChanges.Apply(world, [trees[1], trees[4]], stone, tree, lateTree);

        Assert.That(spawned.Select(id => id.Slot), Is.EqualTo(SlotsOfTheBatchsSpawns));
        Assert.That(tables.Ids(herd.Stones).ToArray(), Is.EqualTo(new[] { spawned[0] }));
        Assert.That(
            tables.Ids(herd.Trees).ToArray(),
            Is.EqualTo(new[] { trees[0], spawned[1], trees[2], trees[3], trees[5], spawned[2] }));
        Assert.That(
            tables.Ids(herd.Trees).ToArray().Select(id => herd.Age.Read(id)),
            Is.EqualTo(AgesAfterTheBatchInIdOrder));
        Assert.That(herd.Place.Read(spawned[0]), Is.EqualTo(new Place(7, 7)));
    }

    // Every way a batch can fall: removals and spawns at the start, the end and the middle of a table, on the
    // same slot and on different ones, in the same table and across tables, with tables growing on the way.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Apply_OverManyRandomBatches_KeepsEveryTableInIdOrderWithEveryValueOnItsEntity(int seed)
    {
        using var host = new WorldHost(startingEntityRows: 2);
        var herd = new HerdModule();
        var churn = new HerdChurn(host.Build([herd]), herd, seed);

        var faults = Enumerable.Range(0, 300).Select(_ => churn.Batch()).Where(fault => fault is not null);

        Assert.That(faults, Is.Empty);
    }

    // A table starts small and doubles: every value has to survive its column being replaced by a larger one.
    [Test]
    public void Apply_OfMoreSpawnsThanATableStartsWith_GrowsItAndKeepsEveryValue()
    {
        using var host = new WorldHost(startingEntityRows: 2);
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var ages = Enumerable.Range(1, WorldHost.MaximumLiveEntityIds).Select(age => (long)age).ToArray();

        var first = SpawnTrees(world, herd, ages[..3]);
        var rest = SpawnTrees(world, herd, ages[3..]);

        Assert.That(first.Concat(rest).Select(id => herd.Age.Read(id)), Is.EqualTo(ages));
        Assert.That(world.EntityTables.Ids(herd.Trees).ToArray(), Is.EqualTo(first.Concat(rest)));
    }

    [Test]
    public void Read_OfAComponentTheEntitysArchetypeLacks_ThrowsNamingTheEntityAndTheComponent()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var ids = StructuralChanges.Apply(world, [], world.EntityTables.Stage(herd.Stones));

        var failure = Assert.Throws<ArgumentException>(() => herd.Age.Read(ids[0]));

        Assert.That(failure.Message, Does.Contain("0#1").And.Contain("'a:age'"));
    }

    // Without this a removed entity's ID would still reach the row it had, which by then is another entity's.
    [Test]
    public void Read_OfARemovedEntity_ThrowsNamingTheEntity()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var ids = SpawnTrees(world, herd, ages: [10, 20]);
        StructuralChanges.Apply(world, [ids[0]]);

        var failure = Assert.Throws<ArgumentException>(() => herd.Age.Read(ids[0]));

        Assert.That(failure.Message, Does.Contain("0#1"));
        Assert.That(herd.Age.Read(ids[1]), Is.EqualTo(20));
    }

    // An ID names one entity for ever: the slot's next entity has another reuse count, and the old ID must not
    // reach its values.
    [Test]
    public void Read_OfAnEntityWhoseSlotWasReused_ThrowsNamingItAndTheNewEntityReadsItsOwnValue()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var old = SpawnTrees(world, herd, ages: [10, 20]);
        StructuralChanges.Apply(world, [old[0]]);
        var young = SpawnTrees(world, herd, ages: [1]);

        var failure = Assert.Throws<ArgumentException>(() => herd.Age.Read(old[0]));

        Assert.That(failure.Message, Does.Contain("0#1").And.Contain("not alive"));
        Assert.That(young[0].Slot, Is.EqualTo(old[0].Slot));
        Assert.That(herd.Age.Read(young[0]), Is.EqualTo(1));
    }

    // The default ID is no entity: slot 0 with a reuse count no live entity has. With nothing spawned there
    // is no row at all to mistake for its own; with slot 0 alive there is one, and it is another entity's.
    [TestCase(0)]
    [TestCase(2)]
    public void Read_OfTheDefaultEntityId_ThrowsNamingIt(int trees)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        SpawnTrees(world, herd, ages: [.. Enumerable.Repeat(10L, trees)]);

        var failure = Assert.Throws<ArgumentException>(() => herd.Age.Read(default(EntityId)));

        Assert.That(failure.Message, Does.Contain("0#0").And.Contain("not alive"));
    }

    // The bug this catches: storage made once and shared by every world built from the same module objects.
    [Test]
    public void Write_ThroughOneWorldsComponent_LeavesTheSameEntityOfAnotherWorldItsValue()
    {
        // Not checked: the test writes the values itself, between two ticks, as no system of a world does.
        // A host a world: the engine's own metric series are one world's, so two worlds never share a sampler.
        using var host = new WorldHost(checksStoreAccess: false);
        using var secondHost = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var first = host.Build([herd]);
        var ageOfTheFirst = herd.Age;
        var inTheFirst = SpawnTrees(first, herd, ages: [10]);
        var second = secondHost.Build([herd]);
        var inTheSecond = SpawnTrees(second, herd, ages: [10]);

        ageOfTheFirst.Write(inTheFirst[0]) = 77;

        Assert.That(inTheSecond[0], Is.EqualTo(inTheFirst[0]));
        Assert.That(herd.Age, Is.Not.SameAs(ageOfTheFirst));
        Assert.That(herd.Age.Read(inTheSecond[0]), Is.EqualTo(10));
        Assert.That(ageOfTheFirst.Read(inTheFirst[0]), Is.EqualTo(77));
    }

    // An archetype is the set of its components (design section 4.3): two modules that name the same set, in
    // any order, mean the same table.
    [Test]
    public void AddArchetype_OfAComponentSetAlreadyRegisteredInAnotherOrder_IsTheSameTable()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        Archetype? again = null;
        var world = host.Build(
        [
            herd,
            new RegisteringModule("b:mod", builder => again = builder.AddArchetype(herd.Age, herd.Place))
            {
                DependsOn = [herd.Id],
            },
        ]);

        var ids = StructuralChanges.Apply(world, [], world.EntityTables.Stage(herd.Trees), world.EntityTables.Stage(again!));

        Assert.That(world.EntityTables.Ids(again!).ToArray(), Is.EqualTo(ids));
        Assert.That(world.EntityTables.Ids(herd.Trees).ToArray(), Is.EqualTo(ids));
    }

    // An entity of an archetype with no component has a row in no store, so no snapshot of the world could
    // hold it and a restore would leave the world saying it is alive with nowhere to find it
    // (work/m2-snapshots/progress.md, T12). The world is refused where the archetype is registered.
    [Test]
    public void Build_WithAnArchetypeOfNoComponents_FailsNamingTheModuleAndWhatToGiveItInstead()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new RegisteringModule("b:mod", builder => builder.AddArchetype())]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            failure.Message,
            Does.Contain("'b:mod'").And.Contain("at least one component").And.Contain("snapshot"));
    }

    [Test]
    public void Build_WithAnArchetypeThatNamesAComponentTwice_FailsNamingTheModuleAndTheComponent()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
        [
            new RegisteringModule("b:mod", builder =>
            {
                var age = builder.AddComponent<long>(HerdModule.AgeId);
                builder.AddArchetype(age, age);
            }),
        ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'b:mod'").And.Contain("'a:age'").And.Contain("twice"));
    }

    // A module object registers once per world it is in. A component it kept from an earlier world would
    // make the new world's entities write the old world's memory.
    [Test]
    public void Build_WithAnArchetypeOfAnotherWorldsComponent_FailsNamingTheModuleAndTheComponent()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        host.Build([herd]);
        var stale = herd.Age;
        var builder = host.Builder([new RegisteringModule("b:mod", builder => builder.AddArchetype(stale))]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'b:mod'").And.Contain("'a:age'").And.Contain("another world"));
    }

    [Test]
    public void Build_WithANegativeNumberOfStartingEntityRows_FailsNamingTheNumber()
    {
        using var host = new WorldHost(startingEntityRows: -3);
        var builder = host.Builder([]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("-3"));
    }

    /// <summary>Spawns one tree per age, at a place made from the age; their IDs in that order.</summary>
    private static EntityId[] SpawnTrees(World world, HerdModule herd, long[] ages)
    {
        var staged = new StagedSpawn[ages.Length];
        for (var i = 0; i < staged.Length; i++)
        {
            staged[i] = world.EntityTables.Stage(herd.Trees);
            herd.Age.Stage(staged[i], ages[i]);
            herd.Place.Stage(staged[i], new Place(ages[i], -ages[i]));
        }

        return StructuralChanges.Apply(world, [], staged);
    }
}
