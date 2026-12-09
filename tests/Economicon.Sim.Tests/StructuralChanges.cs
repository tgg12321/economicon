// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a world does with one tick's removals and spawns, done by hand: its allocator takes the removed IDs
/// back and hands out the new ones, and its tables take the batch. Until systems record spawns and removals
/// through command buffers, this is how a test reaches the tables' batch entry
/// (work/m1-entities/progress.md, T2).
/// </summary>
internal static class StructuralChanges
{
    /// <summary>Removes <paramref name="removed"/>, then spawns every staged row; the new IDs in that order.</summary>
    internal static EntityId[] Apply(World world, EntityId[] removed, params StagedSpawn[] spawned)
    {
        foreach (var entity in removed)
        {
            world.Entities.Remove(entity);
        }

        var ids = new EntityId[spawned.Length];
        for (var i = 0; i < ids.Length; i++)
        {
            ids[i] = world.Entities.Allocate();
        }

        world.EntityTables.Apply(removed, spawned, ids);
        return ids;
    }
}
