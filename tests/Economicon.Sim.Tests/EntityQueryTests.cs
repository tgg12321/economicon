// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system visits the entities that have a set of components through a query: one archetype table after
/// another in the one order of their components' IDs, the rows of each in ascending entity ID order, the
/// values in the world's own memory (design section 4.3; work/m1-entities/progress.md, T1 and T3).
/// </summary>
public class EntityQueryTests
{
    private const int Batches = 300;

    private static readonly string[] EveryKindInComponentIdOrder = ["a", "a+b", "a+b+c", "a+c", "b"];
    private static readonly string[] KindsWithAInComponentIdOrder = ["a", "a+b", "a+b+c", "a+c"];
    private static readonly string[] KindsInSpawnOrder = ["a+b+c", "b", "a+b", "a", "a+c"];

    [Test]
    public void Query_OfAComponentSet_VisitsTheEntitiesThatHaveItWithTheirIdsAndValues()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var ids = SpawnOneOfEachKind(world, herd);

        var visited = AgesVisited(herd);

        // The mule's table comes before the tree's (a:age, a:load, a:place before a:age, a:place), and the
        // stone has no age.
        Assert.That(visited, Is.EqualTo(new[] { (ids[2], 7L), (ids[1], 80L) }));
    }

    [Test]
    public void Advance_WithASystemThatWritesThroughAQuery_ChangesEveryEntityThatHasTheComponents()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var aging = new RegisteringModule(
            "b:aging",
            builder => builder.AddSystem(
                new SystemDeclaration(new NamespacedId("b:age"), SystemPhase.Update, new ActingSystem(_ => GrowOlder(herd)))
                {
                    Writes = [HerdModule.AgeId],
                }))
        {
            DependsOn = [herd.Id],
        };
        var world = host.Build([herd, aging]);
        var ids = SpawnOneOfEachKind(world, herd);

        world.Advance();
        world.Advance();
        world.Advance();

        Assert.That(herd.Age.Read(ids[1]), Is.EqualTo(83));
        Assert.That(herd.Age.Read(ids[2]), Is.EqualTo(10));
        Assert.That(herd.Place.Read(ids[0]), Is.EqualTo(new Place(1, 2)));
    }

    // The allocator hands out the slot freed last, so a new entity's ID usually sorts before rows the table
    // already has (goal.md, "Entity ID order").
    [Test]
    public void Query_AfterSpawnsOnLowReusedSlots_VisitsThemBeforeTheOlderEntitiesOnHigherSlots()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var old = SpawnTrees(world, herd, count: 4);
        StructuralChanges.Apply(world, [old[0], old[2]]);

        // Slot 2 was freed last, so it is handed out first, then slot 0, then a slot never used.
        var young = SpawnTrees(world, herd, count: 3);

        Assert.That(IdsVisited(herd.Aged), Is.EqualTo(new[] { new[] { young[1], old[1], young[0], old[3], young[2] } }));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Query_AfterManyRandomBatches_VisitsEveryLiveEntityInAscendingIdOrderWithinEachTable(int seed)
    {
        using var host = new WorldHost(startingEntityRows: 2);
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var churn = new HerdChurn(world, herd, seed);
        for (var batch = 0; batch < Batches; batch++)
        {
            churn.Batch();
        }

        var visited = IdsVisited(herd.Placed);

        Assert.That(visited, Is.All.Ordered);
        Assert.That(visited.SelectMany(table => table), Is.Unique);
        Assert.That(visited.Sum(table => table.Length), Is.EqualTo(world.Entities.LiveCount).And.Positive);
    }

    // Looking an entity up by its ID lands on the very row the query hands out for it, not on a copy and
    // not on a neighbour, after the rows have moved many times.
    [TestCase(1)]
    [TestCase(2)]
    public void Write_OfALiveEntity_IsTheValueInItsRowOfItsTable(int seed)
    {
        // Not checked: the test writes the values itself, between two ticks, as no system of a world does.
        using var host = new WorldHost(checksStoreAccess: false, startingEntityRows: 2);
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var churn = new HerdChurn(world, herd, seed);
        for (var batch = 0; batch < Batches; batch++)
        {
            churn.Batch();
        }

        var (rows, foundElsewhere) = LookupsOfEveryRow(herd);

        Assert.That(foundElsewhere, Is.Zero);
        Assert.That(rows, Is.EqualTo(world.Entities.LiveCount).And.Positive);
    }

    // The order comes from the components' IDs alone: not from the order the components or the archetypes
    // were registered in, nor from which table got its first entity first, nor from where the query was
    // registered among them.
    [TestCase("a", "b", "c")]
    [TestCase("c", "a", "b")]
    public void Query_OverSeveralArchetypes_VisitsTheirTablesInTheOrderOfTheirComponentIds(
        string first, string second, string third)
    {
        using var host = new WorldHost();
        var kinds = new Dictionary<string, Archetype>(StringComparer.Ordinal);
        EntityQuery? everything = null;
        EntityQuery? withA = null;
        var world = host.Build(
        [
            new RegisteringModule("t:mod", builder =>
            {
                everything = builder.AddQuery();
                var components = new[] { first, second, third }.ToDictionary(
                    name => name, name => (Component)builder.AddComponent<long>(new NamespacedId($"t:{name}")), StringComparer.Ordinal);
                var (a, b, c) = (components["a"], components["b"], components["c"]);
                withA = builder.AddQuery(a);
                kinds["b"] = builder.AddArchetype(b);
                kinds["a+c"] = builder.AddArchetype(c, a);
                kinds["a"] = builder.AddArchetype(a);
                kinds["a+b+c"] = builder.AddArchetype(b, c, a);
                kinds["a+b"] = builder.AddArchetype(b, a);
            }),
        ]);
        var ids = StructuralChanges.Apply(
            world, [], [.. KindsInSpawnOrder.Select(kind => world.EntityTables.Stage(kinds[kind]))]);
        var kindOf = ids.Zip(KindsInSpawnOrder).ToDictionary(pair => pair.First, pair => pair.Second);

        Assert.That(IdsVisited(everything!).Select(table => kindOf[table[0]]), Is.EqualTo(EveryKindInComponentIdOrder));
        Assert.That(IdsVisited(withA!).Select(table => kindOf[table[0]]), Is.EqualTo(KindsWithAInComponentIdOrder));
    }

    [Test]
    public void Read_OfRowsWhoseArchetypeLacksTheComponent_ThrowsNamingTheComponent()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        StructuralChanges.Apply(world, [], world.EntityTables.Stage(herd.Stones));

        var failure = Assert.Throws<ArgumentException>(() => ReadOfEveryTable(herd.Placed, herd.Age));

        Assert.That(failure.Message, Does.Contain("'a:age'").And.Contain("archetype"));
    }

    // A module object registers once per world it is in. Rows of one world read through a component kept
    // from another would be a span over the wrong world's memory, of the wrong length.
    [Test]
    public void Read_OfRowsOfAnotherWorld_ThrowsNamingTheComponent()
    {
        using var host = new WorldHost();
        using var secondHost = new WorldHost();
        var herd = new HerdModule();
        var first = host.Build([herd]);
        SpawnTrees(first, herd, count: 3);
        var placedInTheFirst = herd.Placed;
        var second = secondHost.Build([herd]);
        SpawnTrees(second, herd, count: 1);

        var failure = Assert.Throws<ArgumentException>(() => ReadOfEveryTable(placedInTheFirst, herd.Age));

        Assert.That(failure.Message, Does.Contain("'a:age'").And.Contain("another world"));
    }

    [Test]
    public void Build_WithAQueryOfAnotherWorldsComponent_FailsNamingTheModuleAndTheComponent()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        host.Build([herd]);
        var stale = herd.Age;
        var builder = host.Builder([new RegisteringModule("b:mod", builder => builder.AddQuery(stale))]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'b:mod'").And.Contain("'a:age'").And.Contain("another world"));
    }

    /// <summary>A stone at (1, 2), a tree aged 80 and a mule aged 7; their IDs in that order.</summary>
    private static EntityId[] SpawnOneOfEachKind(World world, HerdModule herd)
    {
        var tables = world.EntityTables;
        var stone = tables.Stage(herd.Stones);
        herd.Place.Stage(stone, new Place(1, 2));
        var tree = tables.Stage(herd.Trees);
        herd.Age.Stage(tree, 80);
        var mule = tables.Stage(herd.Mules);
        herd.Age.Stage(mule, 7);
        return StructuralChanges.Apply(world, [], stone, tree, mule);
    }

    private static EntityId[] SpawnTrees(World world, HerdModule herd, int count)
    {
        var staged = new StagedSpawn[count];
        for (var i = 0; i < count; i++)
        {
            staged[i] = world.EntityTables.Stage(herd.Trees);
        }

        return StructuralChanges.Apply(world, [], staged);
    }

    /// <summary>What a system does with a query: every aged entity is a tick older.</summary>
    private static void GrowOlder(HerdModule herd)
    {
        foreach (var rows in herd.Aged)
        {
            var ages = herd.Age.Write(rows);
            for (var row = 0; row < ages.Length; row++)
            {
                ages[row]++;
            }
        }
    }

    /// <summary>Every entity the herd's aged query visits with the age read beside it, in visit order.</summary>
    private static (EntityId Id, long Age)[] AgesVisited(HerdModule herd)
    {
        var visited = new List<(EntityId, long)>();
        foreach (var rows in herd.Aged)
        {
            var ages = herd.Age.Read(rows);
            for (var row = 0; row < rows.Ids.Length; row++)
            {
                visited.Add((rows.Ids[row], ages[row]));
            }
        }

        return [.. visited];
    }

    /// <summary>The IDs <paramref name="query"/> visits: one list per table, in visit order.</summary>
    private static EntityId[][] IdsVisited(EntityQuery query)
    {
        var visited = new List<EntityId[]>();
        foreach (var rows in query)
        {
            visited.Add(rows.Ids.ToArray());
        }

        return [.. visited];
    }

    /// <summary>
    /// How many rows the herd's placed query visits, and for how many of them a lookup of the row's entity
    /// by ID gives another place in memory than the row's own.
    /// </summary>
    private static (int Rows, int FoundElsewhere) LookupsOfEveryRow(HerdModule herd)
    {
        var count = 0;
        var foundElsewhere = 0;
        foreach (var rows in herd.Placed)
        {
            var places = herd.Place.Write(rows);
            for (var row = 0; row < rows.Ids.Length; row++)
            {
                count++;
                if (!Unsafe.AreSame(ref herd.Place.Write(rows.Ids[row]), ref places[row]))
                {
                    foundElsewhere++;
                }
            }
        }

        return (count, foundElsewhere);
    }

    private static void ReadOfEveryTable(EntityQuery query, Component<long> component)
    {
        foreach (var rows in query)
        {
            component.Read(rows);
        }
    }
}
