// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.IO.Hashing;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>The state of a world as it stands, read the way a hash tick reads it.</summary>
internal static class WorldState
{
    /// <summary>
    /// Every store's hash as it stands, combined the way a hash tick combines them
    /// (<see cref="HashTrail"/>): xxHash3 over them in the world's store order, each as its eight
    /// little-endian bytes. A world restored from a snapshot has closed no hash tick of its own, so this is
    /// how its state is compared with the trail of the run the snapshot came from.
    /// </summary>
    internal static ulong HashOf(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        var hashes = new byte[world.StoreCount * sizeof(ulong)];
        for (var store = 0; store < world.StoreCount; store++)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(
                hashes.AsSpan(store * sizeof(ulong)), world.GetStore(store).Hash());
        }

        return XxHash3.HashToUInt64(hashes);
    }
}
