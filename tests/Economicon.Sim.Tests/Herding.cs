// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// What the command buffer tests do to a <see cref="HerdModule"/> world: declare a system from a lambda,
/// spawn trees before the first tick, and read the ages back in the order a system would visit them.
/// </summary>
internal static class Herding
{
    internal static SystemDeclaration Declared(string id, SystemPhase phase, ContextSystem.Act act) =>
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
