// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>core-load</c> world at the shape the epic's <c>Performance</c> section names: 100,000 entities in
/// four archetypes, ten systems that each visit every entity in parallel chunks, a table store of 65,536
/// rows, 1,000 spawns and 1,000 removals a tick, and every store hashed every tick.
/// </summary>
public class CoreLoadShapeTests
{
    // The stores a tick of the world hashes: the three components, the field and its fold, and the world's
    // own store of its entity IDs.
    private const int Stores = 6;

    // Ticks of the full-size world after its fill: enough that a tick removes as well as spawns.
    private const int ChurnedTicks = 3;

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

    private static CoreLoadWorld TheWorld(CoreLoadModule module, int hashTicks) =>
        new(module, threads: 1, CoreLoadModule.ScenarioChunkSize, hashTicks);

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
}
