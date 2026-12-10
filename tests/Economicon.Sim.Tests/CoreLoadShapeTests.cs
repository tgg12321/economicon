// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The <c>core-load</c> world at the shape the epic's <c>Performance</c> section names: 100,000 entities in
/// four archetypes, ten systems that each visit every entity in parallel chunks, a table store of 65,536
/// rows, 1,000 spawns and 1,000 removals a tick, and every store hashed every tick. The scenario's own size
/// is pinned here, and the same shape is read back off a world built at a size the fast tier can run, since
/// every number of a <c>core-load</c> world is passed in by whoever builds it.
/// </summary>
public class CoreLoadShapeTests
{
    // The stores a tick of the world hashes: the three components, the field and its fold, and the world's
    // own store of its entity IDs.
    private const int Stores = 6;

    // Ticks of the full-size world after its fill: enough that a tick removes as well as spawns.
    private const int ChurnedTicks = 3;

    // The numbers the small world is passed. Every number of a core-load world comes from whoever builds it
    // and none is read from the machine (goal.md, Decisions already made), so the same shape holds at a size
    // the fast tier can run: 400 entities over the four archetypes, 40 of them removed and 40 spawned a
    // tick, a field store of 64 rows, and chunks of 16 so a visit cuts its pass into more chunks than the
    // two threads it runs on.
    private const int SmallEntities = 400;
    private const int SmallChurnPerTick = 40;
    private const int SmallFieldRows = 64;
    private const int SmallChunkSize = 16;
    private const int SmallThreads = 2;

    [Test]
    public void CoreLoadModule_AtItsOwnSize_HasTheShapeThePerformanceSectionNames()
    {
        var module = new CoreLoadModule();

        Assert.Multiple(() =>
        {
            Assert.That(module.Entities, Is.EqualTo(100_000));
            Assert.That(module.EntitiesPerArchetype, Is.EqualTo(25_000));
            Assert.That(CoreLoadModule.Archetypes, Is.EqualTo(4));
            Assert.That(CoreLoadModule.VisitSystems, Is.EqualTo(10));
            Assert.That(module.FieldRows, Is.EqualTo(65_536));
            Assert.That(module.ChurnPerTick, Is.EqualTo(1_000));
            Assert.That(module.FillTicks, Is.EqualTo(100));
        });
    }

    [Test]
    public void Build_AtItsOwnSize_GivesAWorldOfTenVisitSystemsAndAFieldStoreOfItsRows()
    {
        var module = new CoreLoadModule();
        using var host = TheWorld(module, hashTicks: 1);

        var world = host.World;

        Assert.Multiple(() =>
        {
            Assert.That(VisitSystemsOf(world), Is.EqualTo(CoreLoadModule.VisitSystems));
            Assert.That(((TableStore)world.GetStore(CoreLoadModule.FieldId)).RowCount, Is.EqualTo(65_536));
            Assert.That(((TableStore)world.GetStore(CoreLoadModule.TotalId)).RowCount, Is.EqualTo(1));
        });
    }

    [Test]
    [Category("Slow")] // The fill and three ticks of 100,000 entities in a Debug build.
    public void Advance_AtItsOwnSize_FillsToAHundredThousandEntities_AndHashesEveryStoreEveryTick()
    {
        var module = new CoreLoadModule();
        using var host = TheWorld(module, hashTicks: module.FillTicks + ChurnedTicks);
        var world = host.Filled();
        var afterTheFill = world.Entities.ReuseCounters.ToArray();

        for (var churned = 0; churned < ChurnedTicks; churned++)
        {
            world.Advance();
        }

        Assert.Multiple(() =>
        {
            // The world holds what the fill left, so each of the three ticks removed as many entities as it
            // spawned, and the IDs it holds are not the IDs the fill left.
            Assert.That(world.Entities.LiveCount, Is.EqualTo(module.Entities));
            Assert.That(world.Entities.ReuseCounters.ToArray(), Is.Not.EqualTo(afterTheFill));
            Assert.That(world.HashTrail.Count, Is.EqualTo((module.FillTicks + ChurnedTicks) * Stores));
        });
    }

    /// <summary>
    /// The whole shape at a size the fast tier can run, read back off the world the numbers above built: the
    /// four archetypes its entities lie in, the ten visit systems of its schedule, the size the churn holds
    /// it at, the spawns and removals one tick makes, every store hashed at every tick, and a trail that
    /// moves from one tick to the next.
    /// </summary>
    [Test]
    public void CoreLoadWorld_AtASizeItIsPassed_HasTheSameShapeAtEveryTick()
    {
        var module = new CoreLoadModule(SmallEntities, SmallChurnPerTick, SmallFieldRows);
        using var host = new CoreLoadWorld(
            module, SmallThreads, SmallChunkSize, hashTicks: module.FillTicks + ChurnedTicks);
        var world = host.Filled();

        var ticks = TheChurnedTicks(world);

        Assert.Multiple(() =>
        {
            Assert.That(ArchetypesHoldingEntities(world), Is.EqualTo(CoreLoadModule.Archetypes));
            Assert.That(VisitSystemsOf(world), Is.EqualTo(CoreLoadModule.VisitSystems));

            // The churn holds the world at the size it was passed through every tick, and each tick removes
            // and spawns the number it was passed: a tick that removed nothing, spawned nothing or lost an
            // entity moves one of these three.
            Assert.That(ticks.Select(tick => tick.LiveCount), Is.All.EqualTo(SmallEntities));
            Assert.That(ticks.Select(tick => tick.Removals), Is.All.EqualTo(SmallChurnPerTick));
            Assert.That(ticks.Select(tick => tick.Spawns), Is.All.EqualTo(SmallChurnPerTick));

            // Every store at every tick, through the world's own hashing path: the trail holds one entry per
            // store per hash tick, and the world's stores are the load's five and the entity IDs.
            Assert.That(world.HashTrail.StoreCount, Is.EqualTo(Stores));
            Assert.That(
                world.HashTrail.Count, Is.EqualTo((module.FillTicks + ChurnedTicks) * world.HashTrail.StoreCount));

            // No tick's hashes like the tick before it: a world whose systems wrote nothing, or wrote the
            // same thing every tick, would pass everything above.
            Assert.That(ticks.Select(tick => tick.Hash).Distinct().Count(), Is.EqualTo(ChurnedTicks));
        });
    }

    private static CoreLoadWorld TheWorld(CoreLoadModule module, int hashTicks) =>
        new(module, threads: 1, CoreLoadModule.ScenarioChunkSize, hashTicks);

    // Advances the filled world ChurnedTicks ticks, reading back after each what the world holds, what that
    // tick removed and spawned, and the hash its stores were left at.
    private static ChurnedTick[] TheChurnedTicks(World world)
    {
        var ticks = new ChurnedTick[ChurnedTicks];
        var before = LiveIds(world);
        for (var tick = 0; tick < ticks.Length; tick++)
        {
            world.Advance();
            var after = LiveIds(world);
            ticks[tick] = new ChurnedTick(
                world.Entities.LiveCount,
                before.Except(after).Count(),
                after.Except(before).Count(),
                world.FinalStateHash());
            before = after;
        }

        return ticks;
    }

    // The entity IDs the world holds now, as slot and reuse counter: a live slot's counter is odd, since it
    // is bumped on every allocation and every removal.
    private static HashSet<(int Slot, uint Reuse)> LiveIds(World world)
    {
        var reuses = world.Entities.ReuseCounters;
        var live = new HashSet<(int, uint)>();
        for (var slot = 0; slot < reuses.Length; slot++)
        {
            if (reuses[slot] % 2 == 1)
            {
                live.Add((slot, reuses[slot]));
            }
        }

        return live;
    }

    // The archetype tables the world's live entities lie in. Read through the tables themselves, which no
    // store of the world says: the three components span all four archetypes, so the hash trail cannot tell
    // four tables from one.
    private static int ArchetypesHoldingEntities(World world)
    {
        var tables = new HashSet<int>();
        foreach (var (slot, reuse) in LiveIds(world))
        {
            tables.Add(world.EntityTables.Locate(EntityId.Parse(FormattableString.Invariant($"{slot}#{reuse}"))).Table);
        }

        return tables.Count;
    }

    private static int VisitSystemsOf(World world)
    {
        var visits = 0;
        for (var order = 0; order < world.SystemCount; order++)
        {
            for (var visit = 0; visit < CoreLoadModule.VisitSystems; visit++)
            {
                if (world.GetSystem(order) == CoreLoadModule.VisitId(visit))
                {
                    visits++;
                }
            }
        }

        return visits;
    }

    /// <summary>What one churned tick left: the world's size, what it removed and spawned, and its hash.</summary>
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct ChurnedTick(int LiveCount, int Removals, int Spawns, ulong Hash);
}
