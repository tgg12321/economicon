// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The whole hash trail of one fixed small world as one number, compared with a constant: the same seed and
/// commands give the same state on every machine (design section 5), so the run of this test on each of
/// CI's machines (Windows x64, Linux x64, macOS ARM64) holds that machine to the number the others gave.
/// </summary>
public class PinnedTrailTests
{
    private const int Ticks = 120;

    // The fixed world's trail folded into one number, as this test first gave it.
    private const ulong TrailOfTheFixedWorld = 0xD1683802DBC224C4;

    private const int StonesSpawnedEvery = 3;
    private const int StoneRemovedEvery = 5;

    // In ID order: three components, a table and the world's own store of its entity IDs.
    private static readonly string[] StoresInIdOrder = ["a:age", "a:ledger", "a:load", "a:place", "engine:entity-ids"];

    [Test]
    public void Advance_OfAFixedWorldThroughSpawnsRemovalsAndUpdates_LeavesTheTrailEveryMachineLeaves()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = FixedWorld(host, herd);

        Trail.AdvanceTicks(world, Ticks);

        var entries = Trail.EntriesOf(world);
        Assert.That(Trail.Fold(entries), Is.EqualTo(TrailOfTheFixedWorld), $"The trail folds to 0x{Trail.Fold(entries):X16}.");

        // The number is of what the test says it is: every store at every tick, and entities in three
        // archetype tables when the run ended, the stones being those spawned less those removed.
        Assert.That(
            entries.Select(static entry => entry.Store.ToString()),
            Is.EqualTo(Enumerable.Repeat(StoresInIdOrder, Ticks).SelectMany(static stores => stores)));
        Assert.That(world.EntityTables.Ids(herd.Mules).Length, Is.EqualTo(Herding.MulesKept));
        Assert.That(world.EntityTables.Ids(herd.Trees).Length, Is.EqualTo(Herding.TreesKept));
        Assert.That(
            world.EntityTables.Ids(herd.Stones).Length,
            Is.EqualTo(((Ticks - 1) / StonesSpawnedEvery) - ((Ticks - 1) / StoneRemovedEvery)));
    }

    /// <summary>
    /// A world of the herd's three archetypes and one table. Every tick after the first ages the mules and
    /// the trees, removes one of each and spawns one of each (<see cref="Herding.Keeping"/>), moves one
    /// entity of every table, and posts to the ledger; every third tick spawns a stone, and every fifth
    /// removes the stone of the lowest ID.
    /// </summary>
    private static World FixedWorld(WorldHost host, HerdModule herd)
    {
        const int Kinds = 3;
        var keeping = Herding.Keeping(herd, (in SystemContext context) =>
        {
            // The tables with a place come mules, trees, stones, and the first two are never empty.
            var kind = 0;
            foreach (var rows in herd.Placed)
            {
                var places = herd.Place.Write(rows);
                places[(int)(context.Tick % places.Length)] = new Place(context.Tick, kind);
                if (++kind == Kinds && context.Tick % StoneRemovedEvery == 0)
                {
                    context.Remove(rows.Ids[0]);
                }
            }

            if (context.Tick % StonesSpawnedEvery == 0)
            {
                context.Spawn(herd.Stones).Set(herd.Place, new Place(-context.Tick, Kinds));
            }
        });
        var bank = new StoresModule("a:bank", ["a:ledger"], static stores =>
        [
            StoresModule.System(
                "a:posting",
                tick => stores[0].Write<long>(StoresModule.Column)[(int)(tick % StoresModule.Rows)] += tick,
                writes: ["a:ledger"]),
        ]);
        return host.Build([herd, bank, new SystemsModule("b:keepers", [keeping])]);
    }
}
