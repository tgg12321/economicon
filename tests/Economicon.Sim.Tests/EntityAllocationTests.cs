// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class EntityAllocationTests
{
    private const int WarmUpRuns = 100;
    private const int MeasuredRuns = 2_000;
    private const int Trees = 32;

    // Removed and spawned in every batch: a quarter of the table, spread over it, so most rows move.
    private const int Churned = 8;

    /// <summary>
    /// Systems reach an entity's values by its ID every tick, because state holds IDs and never references
    /// (design section 4.3): a byte here is a byte per lookup per tick.
    /// </summary>
    [Test]
    public void ReadAndWrite_OfLiveEntitiesValuesAfterWarmUp_AllocateNothing()
    {
        // Not checked: the test writes the values itself, between two ticks, as no system of a world does.
        using var host = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var ids = Spawn(world, herd, Trees);
        long placesSeen = 0;

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ =>
        {
            foreach (var id in ids)
            {
                herd.Age.Write(id) += 1;
                placesSeen += herd.Place.Read(id).X;
            }
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every run wrote every entity and read every place.
        Assert.That(ids.Select(id => herd.Age.Read(id)), Is.All.EqualTo((long)(WarmUpRuns + MeasuredRuns)));
        Assert.That(placesSeen, Is.EqualTo((long)(WarmUpRuns + MeasuredRuns) * Trees * (Trees + 1) / 2));
    }

    /// <summary>
    /// The batch of spawns and removals is applied every tick. Its lists, its plan and the tables' columns
    /// are taken while the world warms up; from then on a batch moves rows inside them.
    /// </summary>
    [Test]
    public void Apply_OfABatchOfRemovalsAndSpawnsAfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var live = Spawn(world, herd, Trees);
        var removed = new EntityId[Churned];
        var staged = new StagedSpawn[Churned];
        var spawned = new EntityId[Churned];

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            for (var i = 0; i < Churned; i++)
            {
                removed[i] = live[(run + (i * Trees / Churned)) % Trees];
                world.Entities.Remove(removed[i]);
            }

            for (var i = 0; i < Churned; i++)
            {
                // Every other spawn goes to another table than the one whose slot it takes.
                staged[i] = world.EntityTables.Stage(i % 2 == 0 ? herd.Trees : herd.Mules);
                herd.Place.Stage(staged[i], new Place(run, i));
                spawned[i] = world.Entities.Allocate();
                live[(run + (i * Trees / Churned)) % Trees] = spawned[i];
            }

            world.EntityTables.Apply(removed, staged, spawned);
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: the last batch's spawns are there, and the world holds as many as it began with.
        Assert.That(herd.Place.Read(spawned[^1]), Is.EqualTo(new Place(WarmUpRuns + MeasuredRuns - 1, Churned - 1)));
        Assert.That(
            world.EntityTables.Ids(herd.Trees).Length + world.EntityTables.Ids(herd.Mules).Length, Is.EqualTo(Trees));
        Assert.That(world.Entities.LiveCount, Is.EqualTo(Trees));
    }

    /// <summary>
    /// The whole path of a tick's spawns and removals: a system records them through its context, and the
    /// world's command buffer hands them to the allocator and the tables in its own phase. The buffer's
    /// lists and the tables' staging rows are taken while the world warms up.
    /// </summary>
    [Test]
    public void Advance_WithASystemThatSpawnsAndRemovesAfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost(timedTicks: 64);
        var herd = new HerdModule();
        var spawned = 0;
        var world = host.Build([herd, new SystemsModule("b:churner",
        [
            Herding.Declared("b:churn", SystemPhase.Update, (in SystemContext context) =>
            {
                // Every fourth row of every table goes, starting a row further on each tick, and as many
                // come: trees and mules in turn, so half land in another table than the one they left.
                foreach (var rows in herd.Placed)
                {
                    for (var row = (int)(context.Tick % 4); row < rows.Ids.Length; row += 4)
                    {
                        context.Remove(rows.Ids[row]);
                        context.Spawn(spawned++ % 2 == 0 ? herd.Trees : herd.Mules)
                            .Set(herd.Place, new Place(context.Tick, row));
                    }
                }
            }),
        ])]);
        Spawn(world, herd, Trees);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick ran, entities came and went in every one, and as many are left.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(spawned, Is.GreaterThan(WarmUpRuns + MeasuredRuns));
        Assert.That(world.Entities.LiveCount, Is.EqualTo(Trees));
        Assert.That(
            world.EntityTables.Ids(herd.Trees).Length + world.EntityTables.Ids(herd.Mules).Length, Is.EqualTo(Trees));
    }

    /// <summary>
    /// The world sorts the commands of every system each tick before it applies them, and drops a removal
    /// of an entity an earlier command removed. The sort is over the buffer's own lists.
    /// </summary>
    [Test]
    public void Advance_WithSeveralSystemsThatSpawnAndRemoveAfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost(timedTicks: 64);
        var herd = new HerdModule();
        var spawned = 0;

        // The system of each turn replaces another quarter of every table, last row first, so no removal
        // is recorded where the sort puts it; the last system also removes what the first one removed.
        SystemDeclaration Churning(string id, int turn) =>
            Herding.Declared(id, SystemPhase.Update, (in SystemContext context) =>
            {
                foreach (var rows in herd.Placed)
                {
                    for (var row = rows.Ids.Length - 1; row >= 0; row--)
                    {
                        if (row % 4 == (context.Tick + turn) % 4)
                        {
                            context.Remove(rows.Ids[row]);
                            context.Spawn(spawned++ % 2 == 0 ? herd.Trees : herd.Mules)
                                .Set(herd.Place, new Place(context.Tick, row));
                        }
                        else if (turn == 2 && row % 4 == context.Tick % 4)
                        {
                            context.Remove(rows.Ids[row]);
                        }
                    }
                }
            });

        var world = host.Build(
            [herd, new SystemsModule("b:churners", [Churning("b:churn0", 0), Churning("b:churn1", 1), Churning("b:churn2", 2)])]);
        Spawn(world, herd, Trees);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick ran, three quarters of the entities were replaced in each, and
        // as many are left.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(spawned, Is.EqualTo((WarmUpRuns + MeasuredRuns) * Trees * 3 / 4));
        Assert.That(world.Entities.LiveCount, Is.EqualTo(Trees));
    }

    /// <summary>
    /// The whole of a tick with entities in it: a system updates values, removes and spawns, the world
    /// applies the commands, and when the tick closes every component and the entity IDs are hashed where
    /// they lie. The free slots are copied into a list the IDs' store keeps from hash to hash. The same with
    /// the world checking every one of those touches against what the system declared, and not checking.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void Advance_WithSpawnsRemovalsUpdatesAndEveryStoreHashedAfterWarmUp_AllocatesNothing(bool checksStoreAccess)
    {
        using var host = new WorldHost(timedTicks: 64, checksStoreAccess: checksStoreAccess);
        var herd = new HerdModule();

        // One mule more comes on every odd tick and one goes on every even one, so every other tick closes
        // with a slot free for the IDs' store to copy.
        var world = host.Build([herd, new SystemsModule("b:keepers", [Herding.Keeping(herd, (in SystemContext context) =>
        {
            if (context.Tick % 2 == 1)
            {
                context.Spawn(herd.Mules);
                return;
            }

            var mules = herd.Aged.GetEnumerator();
            mules.MoveNext();
            context.Remove(mules.Current.Ids[(int)((context.Tick + 1) % mules.Current.Ids.Length)]);
        })])]);
        NamespacedId[] stores = [HerdModule.AgeId, HerdModule.LoadId, HerdModule.PlaceId, NoEntities.StoreId];

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick ran, every store was hashed at every one of them, and the herd
        // is the size it began at with the one mule more of the last, odd tick.
        Assert.That(world.ChecksStoreAccess, Is.EqualTo(checksStoreAccess));
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(
            stores.Select(store => world.GetStore(store).HashCount), Is.All.EqualTo((long)(WarmUpRuns + MeasuredRuns)));
        Assert.That(world.Entities.LiveCount, Is.EqualTo(Herding.MulesKept + Herding.TreesKept + 1));
    }

    /// <summary>
    /// A system's query runs every tick over every table that has its components. The tables it matches
    /// are worked out when the world is built, and what it hands out are spans over the columns.
    /// </summary>
    [Test]
    public void Query_OverThreeArchetypesAfterWarmUp_AllocatesNothing()
    {
        // Not checked: the test writes the values itself, between two ticks, as no system of a world does.
        using var host = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var world = host.Build([herd]);
        Archetype[] kinds = [herd.Stones, herd.Trees, herd.Mules];
        var ids = StructuralChanges.Apply(
            world, [], [.. Enumerable.Range(0, Trees).Select(i => world.EntityTables.Stage(kinds[i % kinds.Length]))]);
        var tablesVisited = 0;

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ =>
        {
            foreach (var rows in herd.Placed)
            {
                tablesVisited++;
                var places = herd.Place.Write(rows);
                for (var row = 0; row < places.Length; row++)
                {
                    places[row] = new Place(places[row].X + 1, rows.Ids[row].Slot);
                }
            }
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every run visited the three tables and wrote every entity.
        Assert.That(tablesVisited, Is.EqualTo((WarmUpRuns + MeasuredRuns) * kinds.Length));
        Assert.That(
            ids.Select(id => herd.Place.Read(id)),
            Is.EqualTo(ids.Select(id => new Place(WarmUpRuns + MeasuredRuns, id.Slot))));
    }

    /// <summary>Spawns <paramref name="count"/> trees, the nth at place (n, n) counting from 1.</summary>
    private static EntityId[] Spawn(World world, HerdModule herd, int count)
    {
        var staged = new StagedSpawn[count];
        for (var i = 0; i < count; i++)
        {
            staged[i] = world.EntityTables.Stage(herd.Trees);
            herd.Place.Stage(staged[i], new Place(i + 1, i + 1));
        }

        return StructuralChanges.Apply(world, [], staged);
    }
}
