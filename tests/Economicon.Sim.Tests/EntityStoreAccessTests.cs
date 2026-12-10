// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Entity components are stores for a system's declared reads and writes (design section 4.4): a world that
/// checks fails a system that reads or writes a component's values, or records a spawn or a removal of an
/// entity that has the component, without having declared it. Every world checks unless its host says not
/// to, so these tests see the check in a Debug and in a Release test run alike.
/// </summary>
public class EntityStoreAccessTests
{
    private const string Audit = "b:audit";

    /// <summary>The two calls a system reaches a component's values through.</summary>
    public enum Reach
    {
        /// <summary>The value of one entity, by its ID.</summary>
        OneEntity,

        /// <summary>The values of a table's rows, as a query hands them out.</summary>
        Rows,
    }

    [TestCase(Reach.OneEntity)]
    [TestCase(Reach.Rows)]
    public void Advance_WhenASystemReadsAComponentItDidNotDeclare_FailsNamingTheSystemTheComponentAndTheRead(
        Reach reach)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();

        // The place is declared and the age is not: the check is of the component touched, not of any.
        var world = host.Build([herd, Auditing((in SystemContext _) => ReadAges(herd, trees, reach), reads: [HerdModule.PlaceId])]);
        trees = Herding.SpawnTrees(world, herd, 1, 2, 3);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:audit'").And.Contain("'a:age'").And.Contain("reads"));
    }

    [TestCase(Reach.OneEntity)]
    [TestCase(Reach.Rows)]
    public void Advance_WhenASystemWritesAComponentItDeclaredOnlyToRead_FailsNamingTheSystemTheComponentAndTheWrite(
        Reach reach)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, Auditing((in SystemContext _) => WriteAges(herd, trees, reach), reads: [HerdModule.AgeId])]);
        trees = Herding.SpawnTrees(world, herd, 1, 2, 3);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:audit'").And.Contain("'a:age'").And.Contain("writes")
            .And.Contain("only to read"));
        Assert.That(Herding.AgesVisited(herd), Is.EqualTo(new long[] { 1, 2, 3 }));
    }

    [TestCase(Reach.OneEntity)]
    [TestCase(Reach.Rows)]
    public void Advance_WhenASystemWritesAComponentItNeverDeclared_FailsNamingTheSystemTheComponentAndTheWrite(
        Reach reach)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, Auditing((in SystemContext _) => WriteAges(herd, trees, reach), writes: [HerdModule.PlaceId])]);
        trees = Herding.SpawnTrees(world, herd, 1, 2, 3);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:audit'").And.Contain("'a:age'").And.Contain("writes")
            .And.Not.Contain("only to read"));
        Assert.That(Herding.AgesVisited(herd), Is.EqualTo(new long[] { 1, 2, 3 }));
    }

    // A mule has a place, an age and a load. The system declared the first two to write, so the load is the
    // one component its spawn carries that it may not write, declared to read or not at all.
    [TestCase(false)]
    [TestCase(true)]
    public void Advance_WhenASystemSpawnsAnEntityWithAComponentItDidNotDeclareToWrite_FailsNamingTheSystemTheComponentAndTheSpawn(
        bool declaredToRead)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd, Auditing(
            (in SystemContext context) => context.Spawn(herd.Mules),
            reads: declaredToRead ? [HerdModule.LoadId] : [],
            writes: [HerdModule.AgeId, HerdModule.PlaceId])]);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:audit'").And.Contain("'a:load'").And.Contain("spawns"));
    }

    // A tree has a place and an age: the removal takes a row out of both, and the system declared one.
    [TestCase(false)]
    [TestCase(true)]
    public void Advance_WhenASystemRemovesAnEntityWithAComponentItDidNotDeclareToWrite_FailsNamingTheSystemTheComponentAndTheRemoval(
        bool declaredToRead)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, Auditing(
            (in SystemContext context) => context.Remove(trees[1]),
            reads: declaredToRead ? [HerdModule.AgeId] : [],
            writes: [HerdModule.PlaceId])]);
        trees = Herding.SpawnTrees(world, herd, 1, 2, 3);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:audit'").And.Contain("'a:age'").And.Contain("removes"));
    }

    // The load is in no tree: a system that spawns and removes trees has nothing to declare about it.
    [Test]
    public void Advance_WhenASystemTouchesOnlyWhatItDeclared_RunsAndAWriteLetsItReadSpawnAndRemove()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, Auditing(
            (in SystemContext context) =>
            {
                herd.Age.Write(trees[0]) = herd.Age.Read(trees[1]) + herd.Place.Read(trees[0]).X + 5;
                context.Remove(trees[2]);
                context.Spawn(herd.Trees).Set(herd.Age, 40);
            },
            reads: [HerdModule.PlaceId],
            writes: [HerdModule.AgeId, HerdModule.PlaceId])]);
        trees = Herding.SpawnTrees(world, herd, 1, 2, 3);

        world.Advance();

        // The new tree took the slot the removed one left, so it is visited where that one was.
        Assert.That(Herding.AgesVisited(herd), Is.EqualTo(new long[] { 7, 2, 40 }));
    }

    // As `econ bench` builds its worlds, and as a game builds the ones players get.
    [Test]
    public void Advance_OfAWorldBuiltNotToCheck_LetsASystemThatDeclaredNothingReadWriteSpawnAndRemove()
    {
        using var host = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, Auditing((in SystemContext context) =>
        {
            herd.Age.Write(trees[0]) = herd.Age.Read(trees[1]) + 5;
            foreach (var rows in herd.Aged)
            {
                herd.Place.Write(rows)[0] = new Place(herd.Age.Read(rows)[0], 0);
            }

            context.Remove(trees[2]);
            context.Spawn(herd.Mules).Set(herd.Age, 40);
        })]);
        trees = Herding.SpawnTrees(world, herd, 1, 2, 3);

        world.Advance();

        Assert.That(world.ChecksStoreAccess, Is.False);
        Assert.That(Herding.AgesVisited(herd), Is.EqualTo(new long[] { 40, 7, 2 }));
        Assert.That(herd.Place.Read(trees[0]), Is.EqualTo(new Place(7, 0)));
    }

    // As for a table: state changes inside a tick, by a system that said it would. A host reads what it likes.
    [TestCase(Reach.OneEntity)]
    [TestCase(Reach.Rows)]
    public void Write_ToAWorldsComponentWhileNoSystemIsRunning_FailsNamingTheComponentAndThatNoSystemRuns(Reach reach)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var trees = Herding.SpawnTrees(world, herd, 1, 2, 3);
        world.Advance();

        var failure = Assert.Throws<StoreAccessException>(() => WriteAges(herd, trees, reach));

        Assert.That(failure.Message, Does.Contain("'a:age'").And.Contain("writes").And.Contain("no system"));
        Assert.That(Herding.AgesVisited(herd), Is.EqualTo(new long[] { 1, 2, 3 }));
    }

    private static SystemsModule Auditing(
        ContextSystem.Act act, NamespacedId[]? reads = null, NamespacedId[]? writes = null) =>
        new("b:auditors",
        [
            new SystemDeclaration(new NamespacedId(Audit), SystemPhase.Update, new ContextSystem(act))
            {
                Reads = reads ?? [],
                Writes = writes ?? [],
            },
        ]);

    private static void ReadAges(HerdModule herd, EntityId[] trees, Reach reach)
    {
        if (reach == Reach.OneEntity)
        {
            _ = herd.Age.Read(trees[0]);
            return;
        }

        foreach (var rows in herd.Aged)
        {
            _ = herd.Age.Read(rows);
        }
    }

    private static void WriteAges(HerdModule herd, EntityId[] trees, Reach reach)
    {
        if (reach == Reach.OneEntity)
        {
            herd.Age.Write(trees[0]) = 9;
            return;
        }

        foreach (var rows in herd.Aged)
        {
            herd.Age.Write(rows)[0] = 9;
        }
    }
}
