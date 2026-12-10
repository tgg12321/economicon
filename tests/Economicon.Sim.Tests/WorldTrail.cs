// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// A world's hash trail as an array, oldest tick first: what two runs are compared by.
/// </summary>
internal static class WorldTrail
{
    internal static HashTrailEntry[] Of(World world)
    {
        var entries = new HashTrailEntry[world.HashTrail.Count];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = world.HashTrail[i];
        }

        return entries;
    }

    /// <summary>The trail <paramref name="world"/> leaves once it has run <paramref name="ticks"/> more ticks.</summary>
    internal static HashTrailEntry[] After(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return Of(world);
    }
}
