// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// What the command buffer tests do to a <see cref="HerdModule"/> world: declare a system from a lambda,
/// spawn trees before the first tick, and read the ages back in the order a system would visit them.
/// </summary>
internal static class Herding
{
    /// <summary>How many mules and how many trees <see cref="Keeping"/> spawns in the world's first tick.</summary>
    internal const int MulesKept = 4;
    internal const int TreesKept = 8;

    // What the first mules and trees are aged, far from what a later one starts at, so no two entities of a
    // table ever hold the same age.
    private const long AgeOfTheFirstKept = 1_000;

    /// <summary>
    /// A system that keeps a herd going through the calls a mod uses, the same way in every world: the first
    /// tick spawns the mules and the trees; every later tick ages each of them by one, removes one entity of
    /// each of the two tables and spawns a tree and a mule, then does <paramref name="also"/>. So every tick
    /// updates values, removes and spawns, and the tables stay the size they began at.
    /// </summary>
    internal static SystemDeclaration Keeping(HerdModule herd, ContextSystem.Act? also = null) =>
        new(new NamespacedId("b:keeping"), SystemPhase.Update, new ContextSystem((in SystemContext context) =>
        {
            if (context.Tick == 0)
            {
                for (var i = 0; i < MulesKept + TreesKept; i++)
                {
                    var kept = context.Spawn(i < MulesKept ? herd.Mules : herd.Trees);
                    kept.Set(herd.Age, AgeOfTheFirstKept + i);
                    kept.Set(herd.Place, new Place(i, -i));
                }

                return;
            }

            foreach (var rows in herd.Aged)
            {
                var ages = herd.Age.Write(rows);
                for (var row = 0; row < ages.Length; row++)
                {
                    ages[row]++;
                }

                context.Remove(rows.Ids[(int)(context.Tick % rows.Ids.Length)]);
            }

            var tree = context.Spawn(herd.Trees);
            tree.Set(herd.Age, context.Tick * 3);
            tree.Set(herd.Place, new Place(context.Tick, 0));
            var mule = context.Spawn(herd.Mules);
            mule.Set(herd.Age, (context.Tick * 3) + 1);
            mule.Set(herd.Load, new Load(Tons: context.Tick, Crates: 1, Hold: 2));
            also?.Invoke(in context);
        }))
        {
            Writes = [HerdModule.AgeId, HerdModule.LoadId, HerdModule.PlaceId],
        };

    /// <summary>
    /// A system that does <paramref name="act"/> and declared every component of the herd to write, so it
    /// may read and write any value and spawn and remove any entity of the herd.
    /// </summary>
    internal static SystemDeclaration Declared(string id, SystemPhase phase, ContextSystem.Act act) =>
        new(new NamespacedId(id), phase, new ContextSystem(act))
        {
            Writes = [HerdModule.AgeId, HerdModule.LoadId, HerdModule.PlaceId],
        };

    /// <summary>A system that does <paramref name="act"/> and declared no store.</summary>
    internal static SystemDeclaration DeclaringNothing(string id, SystemPhase phase, ContextSystem.Act act) =>
        new(new NamespacedId(id), phase, new ContextSystem(act));

    /// <summary>Spawns a tree of each of <paramref name="ages"/> before the world's first tick; their IDs in that order.</summary>
    internal static EntityId[] SpawnTrees(World world, HerdModule herd, params long[] ages)
    {
        var staged = new StagedSpawn[ages.Length];
        for (var i = 0; i < ages.Length; i++)
        {
            staged[i] = world.EntityTables.Stage(herd.Trees);
            herd.Age.Stage(staged[i], ages[i]);
        }

        return StructuralChanges.Apply(world, [], staged);
    }

    /// <summary>The age of every tree and mule, in the order a query visits them: ascending entity ID in each table.</summary>
    internal static long[] AgesVisited(HerdModule herd)
    {
        var ages = new List<long>();
        foreach (var rows in herd.Aged)
        {
            ages.AddRange(herd.Age.Read(rows));
        }

        return [.. ages];
    }
}
