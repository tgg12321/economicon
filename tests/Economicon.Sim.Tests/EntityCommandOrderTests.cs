// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;
using static Economicon.Sim.Tests.Herding;

namespace Economicon.Sim.Tests;

/// <summary>
/// The order the world applies a tick's spawns and removals in: systems in schedule order, a system's
/// removals in ascending entity ID order, then its spawns in the order it recorded them (design section
/// 4.4; work/m1-entities/progress.md, T4 and T5). The order shows in the IDs the spawns are handed, because
/// the allocator reuses the slot freed last first. Every world here starts with trees on slots 0 upwards.
/// </summary>
public class EntityCommandOrderTests
{
    [Test]
    public void Advance_WithCommandsRecordedAgainstTheScheduleOrder_AppliesThemInScheduleOrder()
    {
        // Not checked: the test records the commands itself, between two ticks, as no system of a world does.
        using var host = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var world = host.Build([herd, Idle("b:first", "b:second", "b:third")]);
        var trees = SpawnTrees(world, herd, 10, 20, 30, 40);

        // Recorded last system first, which systems that run one after another never do by themselves.
        var third = ContextOf(world, "b:third");
        third.Spawn(herd.Trees).Set(herd.Age, 300);
        third.Spawn(herd.Trees).Set(herd.Age, 301);
        ContextOf(world, "b:second").Remove(trees[1]);
        ContextOf(world, "b:first").Remove(trees[2]);
        world.Advance();

        // In schedule order slot 2 is freed, then slot 1, so the third system's spawns take slot 1, then 2:
        // neither the order recorded in nor entity ID order across the two systems gives that.
        Assert.That(AgesVisited(herd), Is.EqualTo(new long[] { 10, 300, 301, 40 }));
    }

    [Test]
    public void Remove_RecordedInDescendingIdOrder_IsAppliedInAscendingIdOrder()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, new SystemsModule("b:churner", [Declared("b:churn", SystemPhase.Update,
            (in SystemContext context) =>
            {
                if (context.Tick == 0)
                {
                    context.Remove(trees[3]);
                    context.Remove(trees[2]);
                    context.Remove(trees[1]);
                }
                else
                {
                    context.Spawn(herd.Trees).Set(herd.Age, 100);
                    context.Spawn(herd.Trees).Set(herd.Age, 101);
                    context.Spawn(herd.Trees).Set(herd.Age, 102);
                }
            })])]);
        trees = SpawnTrees(world, herd, 10, 20, 30, 40);

        world.Advance();
        world.Advance();

        // Slots 1, 2 and 3 were freed in that order, so the next spawns are handed slot 3, then 2, then 1.
        Assert.That(AgesVisited(herd), Is.EqualTo(new long[] { 10, 102, 101, 100 }));
    }

    // How a spawn takes its place in the sort: after its own system's removals, whichever was recorded
    // first, and before the next system's commands.
    [Test]
    public void Spawn_RecordedBesideRemovals_TakesItsIdAfterItsOwnSystemsRemovalsAndBeforeTheNextSystems()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, new SystemsModule("b:churner",
        [
            Declared("b:first", SystemPhase.Update, (in SystemContext context) =>
            {
                context.Spawn(herd.Trees).Set(herd.Age, 100);
                context.Remove(trees[1]);
            }),
            Declared("b:second", SystemPhase.Update, (in SystemContext context) =>
            {
                context.Remove(trees[2]);
                context.Spawn(herd.Trees).Set(herd.Age, 200);
            }),
        ])]);
        trees = SpawnTrees(world, herd, 10, 20, 30, 40);

        world.Advance();

        // Each system's spawn is on the slot that system freed.
        Assert.That(AgesVisited(herd), Is.EqualTo(new long[] { 10, 100, 200, 40 }));
    }

    [Test]
    public void Remove_OfOneEntityTwiceByOneSystem_RemovesItOnce()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, new SystemsModule("b:churner", [Declared("b:churn", SystemPhase.Update,
            (in SystemContext context) =>
            {
                if (context.Tick == 0)
                {
                    context.Remove(trees[1]);
                    context.Remove(trees[1]);
                }
                else
                {
                    context.Spawn(herd.Trees).Set(herd.Age, 100);
                    context.Spawn(herd.Trees).Set(herd.Age, 101);
                }
            })])]);
        trees = SpawnTrees(world, herd, 10, 20, 30);

        world.Advance();
        var liveAfterTheRemovals = world.Entities.LiveCount;
        world.Advance();

        // Slot 1 was freed once: the next spawn takes it and the one after takes a slot never used.
        Assert.That(liveAfterTheRemovals, Is.EqualTo(2));
        Assert.That(AgesVisited(herd), Is.EqualTo(new long[] { 10, 100, 30, 101 }));
    }

    [Test]
    public void Remove_OfOneEntityByTwoSystems_RemovesItOnceAndLeavesTheEntityThatTookItsSlot()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, new SystemsModule("b:churner",
        [
            Declared("b:first", SystemPhase.Update, (in SystemContext context) =>
            {
                context.Remove(trees[1]);
                context.Spawn(herd.Trees).Set(herd.Age, 100);
            }),
            Declared("b:second", SystemPhase.Update, (in SystemContext context) => context.Remove(trees[1])),
        ])]);
        trees = SpawnTrees(world, herd, 10, 20, 30);

        world.Advance();

        Assert.That(AgesVisited(herd), Is.EqualTo(new long[] { 10, 100, 30 }));
        Assert.That(world.Entities.LiveCount, Is.EqualTo(3));
    }

    // The tick's spawns and removals are already applied when a Publish system runs, and nothing is carried
    // into the next tick (work/m1-entities/progress.md, T5).
    [Test]
    public void Spawn_RecordedByAPublishSystem_FailsNamingTheSystemAndTheTick()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:latecomer", [Declared("b:late", SystemPhase.Publish,
            (in SystemContext context) =>
            {
                if (context.Tick == 2)
                {
                    context.Spawn(herd.Trees);
                }
            })])]);
        world.Advance();
        world.Advance();

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:late'").And.Contain("tick 2").And.Contain("spawn"));
        Assert.That(world.Entities.LiveCount, Is.Zero);
    }

    [Test]
    public void Remove_RecordedByAPublishSystem_FailsNamingTheSystemAndTheTick()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, new SystemsModule("b:latecomer", [Declared("b:late", SystemPhase.Publish,
            (in SystemContext context) => context.Remove(trees[1]))])]);
        trees = SpawnTrees(world, herd, 10, 20, 30);

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:late'").And.Contain("tick 0").And.Contain("remove"));
        Assert.That(AgesVisited(herd), Is.EqualTo(new long[] { 10, 20, 30 }));
    }

    // A part's step in the engine's own phase runs after the world applied the tick's changes, as a
    // Publish system does.
    [Test]
    public void Spawn_RecordedByAStepOfTheEnginesPhase_FailsNamingTheStepAndTheTick()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var step = Declared("b:step", SystemPhase.ApplyStructuralChanges, (in SystemContext context) => context.Spawn(herd.Trees));
        var world = host.Build([herd, new RegisteringModule("b:stepper", builder => builder.AddPart(new StepPart(step)))]);

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:step'").And.Contain("tick 0"));
    }

    // The default ID with slot 0 alive, and an ID no allocator of this world ever handed out.
    [TestCase("0#0")]
    [TestCase("9#1")]
    public void Remove_OfAnEntityThatNeverLived_FailsWhenRecordedNamingTheEntityTheSystemAndTheTick(string entity)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var ranAfterIt = false;
        var world = host.Build([herd, new SystemsModule("b:fellers",
        [
            Declared("b:fell", SystemPhase.Update, (in SystemContext context) =>
            {
                if (context.Tick == 1)
                {
                    context.Remove(EntityId.Parse(entity));
                    ranAfterIt = true;
                }
            }),
        ])]);
        SpawnTrees(world, herd, 10, 20, 30);
        world.Advance();

        var failure = Assert.Throws<ArgumentException>(world.Advance);

        Assert.That(failure.Message, Does.Contain(entity).And.Contain("'b:fell'").And.Contain("tick 1"));

        // It failed where the system recorded it: the system went no further and the world is as tick 1 found it.
        Assert.That(ranAfterIt, Is.False);
        Assert.That(world.Tick, Is.EqualTo(1));
        Assert.That(AgesVisited(herd), Is.EqualTo(new long[] { 10, 20, 30 }));
    }

    [Test]
    public void Remove_OfAnEntityRemovedInAnEarlierTick_FailsNamingTheEntityTheSystemAndTheTick()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, new SystemsModule("b:fellers", [Declared("b:fell", SystemPhase.Update,
            (in SystemContext context) => context.Remove(trees[1]))])]);
        trees = SpawnTrees(world, herd, 10, 20, 30);
        world.Advance();

        var failure = Assert.Throws<ArgumentException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("1#1").And.Contain("'b:fell'").And.Contain("tick 1"));
        Assert.That(AgesVisited(herd), Is.EqualTo(new long[] { 10, 30 }));
    }

    /// <summary>A module of Update systems that do nothing, which run in the order of their IDs.</summary>
    private static SystemsModule Idle(params string[] ids) =>
        new("b:idlers", [.. ids.Select(id => Declared(id, SystemPhase.Update, (in SystemContext _) => { }))]);

    /// <summary>What the world's next tick will hand the system <paramref name="id"/>: what that system records through.</summary>
    private static SystemContext ContextOf(World world, string id)
    {
        var order = Enumerable.Range(0, world.SystemCount).Single(at => world.GetSystem(at) == new NamespacedId(id));
        return world.ContextAt(order);
    }
}
