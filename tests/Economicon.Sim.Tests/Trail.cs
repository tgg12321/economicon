// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>What the tests of a world's hash trail read off it: its entries, and where two trails first differ.</summary>
internal static class Trail
{
    /// <summary>Every entry <paramref name="world"/>'s trail holds, oldest hash tick first.</summary>
    internal static HashTrailEntry[] EntriesOf(World world)
    {
        var entries = new HashTrailEntry[world.HashTrail.Count];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = world.HashTrail[i];
        }

        return entries;
    }

    /// <summary>The index of the first entry two trails differ in, or -1 when they do not.</summary>
    internal static int FirstDifference(HashTrailEntry[] trail, HashTrailEntry[] other)
    {
        for (var i = 0; i < trail.Length && i < other.Length; i++)
        {
            if (trail[i] != other[i])
            {
                return i;
            }
        }

        return trail.Length == other.Length ? -1 : int.Min(trail.Length, other.Length);
    }

    internal static void AdvanceTicks(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    /// <summary>Advances two worlds tick by tick, the first one first.</summary>
    internal static void AdvanceInTurn(World first, World second, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            first.Advance();
            second.Advance();
        }
    }
}
