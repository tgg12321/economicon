// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system records spawns and removals through its context, and nothing changes until the world applies
/// them at <see cref="SystemPhase.ApplyStructuralChanges"/>: the systems of the phases before it see the
/// world as the tick found it, and the <see cref="SystemPhase.Publish"/> systems of that tick and every
/// system of the next see the change (design section 4.4; work/m1-entities/progress.md, T4).
/// </summary>
public class EntityCommandTests
{
    private const long SownAge = 3;

    private static readonly SystemPhase[] PhasesOfATick =
    [
        SystemPhase.ApplyCommands, SystemPhase.PreUpdate, SystemPhase.Update, SystemPhase.PostUpdate,
        SystemPhase.Publish,
    ];

    [Test]
    public void Spawn_RecordedInUpdate_IsNotSeenByAPostUpdateSystemOfTheSameTick()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var seen = new List<Sight>();
        var world = host.Build([herd, SowingAtTickZero(herd), Onlooker(herd, SystemPhase.PostUpdate, seen)]);

        world.Advance();

        Assert.That(seen, Is.EqualTo(new[] { new Sight(Tick: 0, Ages: [], Live: 0) }));
    }

    [Test]
    public void Spawn_RecordedInUpdate_IsSeenWithItsValuesByAPublishSystemOfTheSameTick()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var seen = new List<Sight>();
        var world = host.Build([herd, SowingAtTickZero(herd), Onlooker(herd, SystemPhase.Publish, seen)]);

        world.Advance();

        Assert.That(seen, Is.EqualTo(new[] { new Sight(Tick: 0, Ages: [SownAge], Live: 1) }));
    }

    [TestCaseSource(nameof(PhasesOfATick))]
    public void Spawn_RecordedInOneTick_IsSeenByASystemOfEveryPhaseOfTheNextTick(SystemPhase phase)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var seen = new List<Sight>();
        var world = host.Build([herd, SowingAtTickZero(herd), Onlooker(herd, phase, seen)]);

        world.Advance();
        world.Advance();

        Assert.That(seen[1], Is.EqualTo(new Sight(Tick: 1, Ages: [SownAge], Live: 1)));
    }

    [Test]
    public void Remove_RecordedInUpdate_IsNotSeenByAPostUpdateSystemOfTheSameTick()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var seen = new List<Sight>();
        var felled = new EntityId[1];
        var world = host.Build([herd, FellingAtTickZero(felled), Onlooker(herd, SystemPhase.PostUpdate, seen, felled)]);
        felled[0] = SpawnTrees(world, herd, 10, 20, 30)[1];

        world.Advance();

        Assert.That(seen, Is.EqualTo(new[] { new Sight(Tick: 0, Ages: [10, 20, 30], Live: 3, Found: true) }));
    }

    [Test]
    public void Remove_RecordedInUpdate_IsSeenByAPublishSystemOfTheSameTick()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var seen = new List<Sight>();
        var felled = new EntityId[1];
        var world = host.Build([herd, FellingAtTickZero(felled), Onlooker(herd, SystemPhase.Publish, seen, felled)]);
        felled[0] = SpawnTrees(world, herd, 10, 20, 30)[1];

        world.Advance();

        Assert.That(seen, Is.EqualTo(new[] { new Sight(Tick: 0, Ages: [10, 30], Live: 2, Found: false) }));
    }

    [TestCaseSource(nameof(PhasesOfATick))]
    public void Remove_RecordedInOneTick_IsSeenByASystemOfEveryPhaseOfTheNextTick(SystemPhase phase)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var seen = new List<Sight>();
        var felled = new EntityId[1];
        var world = host.Build([herd, FellingAtTickZero(felled), Onlooker(herd, phase, seen, felled)]);
        felled[0] = SpawnTrees(world, herd, 10, 20, 30)[1];

        world.Advance();
        world.Advance();

        Assert.That(seen[1], Is.EqualTo(new Sight(Tick: 1, Ages: [10, 30], Live: 2, Found: false)));
    }

    /// <summary>A module whose one Update system records, in tick 0 alone, the spawn of a tree of <see cref="SownAge"/>.</summary>
    private static SystemsModule SowingAtTickZero(HerdModule herd) =>
        new("b:sower", [System("b:sow", SystemPhase.Update, (in SystemContext context) =>
        {
            if (context.Tick == 0)
            {
                context.Spawn(herd.Trees).Set(herd.Age, SownAge);
            }
        })]);

    /// <summary>A module whose one Update system records, in tick 0 alone, the removal of <paramref name="felled"/>'s entity.</summary>
    private static SystemsModule FellingAtTickZero(EntityId[] felled) =>
        new("b:feller", [System("b:fell", SystemPhase.Update, (in SystemContext context) =>
        {
            if (context.Tick == 0)
            {
                context.Remove(felled[0]);
            }
        })]);

    /// <summary>
    /// A module whose one system, in <paramref name="phase"/>, writes down what it sees of the world's
    /// entities each tick. Its ID sorts before the recording systems', so in their phase it runs first.
    /// </summary>
    private static SystemsModule Onlooker(HerdModule herd, SystemPhase phase, List<Sight> seen, EntityId[]? sought = null) =>
        new("a:onlooker", [System("a:look", phase, (in SystemContext context) =>
            seen.Add(new Sight(
                context.Tick,
                AgesVisited(herd),
                LiveCount(herd.Placed),
                sought is not null && HasAnAge(herd, sought[0]))))]);

    private static SystemDeclaration System(string id, SystemPhase phase, ContextSystem.Act act) =>
        new(new NamespacedId(id), phase, new ContextSystem(act));

    /// <summary>Spawns a tree of each of <paramref name="ages"/> before the world's first tick; their IDs in that order.</summary>
    private static EntityId[] SpawnTrees(World world, HerdModule herd, params long[] ages)
    {
        var staged = new StagedSpawn[ages.Length];
        for (var i = 0; i < ages.Length; i++)
        {
            staged[i] = world.EntityTables.Stage(herd.Trees);
            herd.Age.Stage(staged[i], ages[i]);
        }

        return StructuralChanges.Apply(world, [], staged);
    }

    private static long[] AgesVisited(HerdModule herd)
    {
        var ages = new List<long>();
        foreach (var rows in herd.Aged)
        {
            ages.AddRange(herd.Age.Read(rows));
        }

        return [.. ages];
    }

    private static int LiveCount(EntityQuery everything)
    {
        var live = 0;
        foreach (var rows in everything)
        {
            live += rows.Ids.Length;
        }

        return live;
    }

    // A lookup of an entity that is gone throws (questions.md, A9), which is how a system finds it gone.
    private static bool HasAnAge(HerdModule herd, EntityId entity)
    {
        try
        {
            herd.Age.Read(entity);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>What a system saw in one tick: every age in visit order, the entities its query held, and whether a lookup found the one sought.</summary>
    private sealed record Sight(long Tick, long[] Ages, int Live, bool Found = false)
    {
        public bool Equals(Sight? other) =>
            other is not null && Tick == other.Tick && Live == other.Live && Found == other.Found
            && Ages.AsSpan().SequenceEqual(other.Ages);

        public override int GetHashCode() => HashCode.Combine(Tick, Live, Found, Ages.Length);

        public override string ToString() => $"tick {Tick}: ages [{string.Join(", ", Ages)}], {Live} live, found {Found}";
    }
}
