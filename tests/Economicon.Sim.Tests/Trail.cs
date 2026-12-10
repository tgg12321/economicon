// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;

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

    /// <summary>
    /// One number for a whole trail: the hash of every entry's tick and hash in the trail's order, each
    /// written little-endian, so the number is the same on every machine for the same trail.
    /// </summary>
    internal static ulong Fold(HashTrailEntry[] entries)
    {
        const int EntryBytes = 2 * sizeof(ulong);
        var bytes = new byte[entries.Length * EntryBytes];
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = bytes.AsSpan(i * EntryBytes, EntryBytes);
            BinaryPrimitives.WriteInt64LittleEndian(entry, entries[i].Tick);
            BinaryPrimitives.WriteUInt64LittleEndian(entry[sizeof(long)..], entries[i].Hash);
        }

        return StateHash.Of(bytes);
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
