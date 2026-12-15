// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;
using static Economicon.Sim.Tests.Herding;

namespace Economicon.Sim.Tests;

// What a watch says about an entity: a field of one component it holds, every field of every component it
// holds, and its removal, after which the watch has nothing left to compare.
public class WatchedEntityTests
{
    [Test]
    public void Watch_OfAnEntitysField_LogsEachTickThatMovedIt()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:keeper", [Aging(herd)])]);
        var trees = SpawnTrees(world, herd, 10, 20);

        world.Watch(StateQuery.OfAField(HerdModule.AgeId, trees[0], 0));
        world.Advance();
        world.Advance();

        string[] expected =
        [
            FormattableString.Invariant($"tick 0 b:aging (b:keeper): a:age/{trees[0]}/0 10 -> 11"),
            FormattableString.Invariant($"tick 1 b:aging (b:keeper): a:age/{trees[0]}/0 11 -> 12"),
        ];
        Assert.That(ChangesOf(world), Is.EqualTo(expected));
    }

    [Test]
    public void Watch_OfAnEntity_LogsAFieldOfEveryComponentItHolds()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:keeper", [Moving(herd)])]);
        var trees = SpawnTrees(world, herd, 10);

        world.Watch(TheEntity(trees[0]));
        world.Advance();

        string[] expected =
        [
            FormattableString.Invariant($"tick 0 b:moving (b:keeper): a:age/{trees[0]}/0 10 -> 11"),
            FormattableString.Invariant($"tick 0 b:moving (b:keeper): a:place/{trees[0]}/0 0 -> 3"),
        ];
        Assert.That(ChangesOf(world), Is.EqualTo(expected));
    }

    [Test]
    public void Watch_OfAnEntityATickRemoves_LogsTheRemovalAndThenStaysSilent()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:keeper", [Aging(herd), Removing(herd)])]);
        var trees = SpawnTrees(world, herd, 10, 20);

        world.Watch(TheEntity(trees[0]));
        world.Advance();
        world.Advance();
        world.Advance();

        string[] expected =
        [
            FormattableString.Invariant($"tick 0 b:aging (b:keeper): a:age/{trees[0]}/0 10 -> 11"),
            FormattableString.Invariant(
                $"tick 0 engine:apply-structural-changes (engine:entities): {trees[0]} gone"),
        ];
        Assert.That(ChangesOf(world), Is.EqualTo(expected));
        Assert.That(world.WatchedChangesLogged, Is.EqualTo(2));
    }

    [Test]
    public void Watch_OfAnEntityTheWorldHasNot_IsRefusedWithHowManyAreAlive()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:keeper", [Aging(herd)])]);
        var trees = SpawnTrees(world, herd, 10);
        var gone = trees[0];
        _ = StructuralChanges.Apply(world, [gone]);

        var refused = Assert.Throws<ArgumentException>(() => world.Watch(TheEntity(gone)));

        Assert.That(refused!.Message, Does.Contain("is not alive in this world, which has 0 alive"));
    }

    [Test]
    public void GetWatchedChange_PastTheCapacity_ReadsTheLatestChangesAndCountsThemAll()
    {
        using var host = new WorldHost(watchedChanges: 2);
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:keeper", [Aging(herd)])]);
        var trees = SpawnTrees(world, herd, 10);

        world.Watch(StateQuery.OfAField(HerdModule.AgeId, trees[0], 0));
        world.Advance();
        world.Advance();
        world.Advance();

        string[] expected =
        [
            FormattableString.Invariant($"tick 1 b:aging (b:keeper): a:age/{trees[0]}/0 11 -> 12"),
            FormattableString.Invariant($"tick 2 b:aging (b:keeper): a:age/{trees[0]}/0 12 -> 13"),
        ];
        Assert.That(ChangesOf(world), Is.EqualTo(expected));
        Assert.That(world.WatchedChangeCount, Is.EqualTo(2));
        Assert.That(world.WatchedChangesLogged, Is.EqualTo(3));
    }

    [Test]
    public void Build_WithNoRoomForAChange_FailsSayingAWatchKeepsAtLeastOne()
    {
        using var host = new WorldHost(watchedChanges: 0);
        var builder = host.Builder([new HerdModule()]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure!.Message, Does.Contain("must keep at least one change, not 0"));
    }

    [Test]
    public void Advance_WithTheWorldsChecksOff_RunsNoWatchCodeAtAll()
    {
        using var host = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:keeper", [Aging(herd)])]);
        _ = SpawnTrees(world, herd, 10);

        world.Advance();

        // The whole watch path with the checks off: World.Tick.cs tests _watches, which stays null because
        // Watch refuses, so nothing of Watches is reached.
        Assert.That(world.Watching, Is.False);
        Assert.That(world.WatchedChangeCount, Is.Zero);
        Assert.That(world.WatchedChangesLogged, Is.Zero);
    }

    private static StateQuery TheEntity(EntityId entity)
    {
        var text = entity.ToString();
        Assert.That(StateQuery.ReasonItIsNotAQuery(text, out var query), Is.Null, text);

        return query;
    }

    // Ages every tree and mule by one, the simplest system that moves a watched field every tick.
    private static SystemDeclaration Aging(HerdModule herd) =>
        Declared("b:aging", SystemPhase.Update, (in SystemContext context) =>
        {
            foreach (var rows in herd.Aged)
            {
                var ages = herd.Age.Write(rows);
                for (var row = 0; row < ages.Length; row++)
                {
                    ages[row]++;
                }
            }
        });

    // Moves and ages every tree and mule, so one system changes two of the components an entity holds.
    private static SystemDeclaration Moving(HerdModule herd) =>
        Declared("b:moving", SystemPhase.Update, (in SystemContext context) =>
        {
            foreach (var rows in herd.Aged)
            {
                var ages = herd.Age.Write(rows);
                var places = herd.Place.Write(rows);
                for (var row = 0; row < ages.Length; row++)
                {
                    ages[row]++;
                    places[row] = new Place(3, 0);
                }
            }
        });

    // Removes the first tree the world holds, in the tick, the way a mod's system does.
    private static SystemDeclaration Removing(HerdModule herd) =>
        Declared("b:removing", SystemPhase.Update, (in SystemContext context) =>
        {
            foreach (var rows in herd.Aged)
            {
                if (rows.Ids.Length > 0 && context.Tick == 0)
                {
                    context.Remove(rows.Ids[0]);
                }

                return;
            }
        });

    private static string[] ChangesOf(World world)
    {
        var changes = new string[world.WatchedChangeCount];
        for (var i = 0; i < changes.Length; i++)
        {
            changes[i] = world.GetWatchedChange(i).ToString();
        }

        return changes;
    }
}
