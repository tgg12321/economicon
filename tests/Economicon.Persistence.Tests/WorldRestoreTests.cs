// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.IO.Hashing;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A world restored from a snapshot: the state hash of the world the snapshot was taken from, every piece of
/// state that lives outside the stores, and the refusal of a world whose stores are not the snapshot's
/// (work/m2-snapshots/goal.md, "Restore and carrying on without a session").
/// </summary>
public class WorldRestoreTests
{
    private const int FewTicks = 4;

    [Test]
    public void RestoreInto_AWorldBuiltFromTheSameModulesAndInputs_GivesItTheSavedWorldsStateHash()
    {
        using var saving = new SnapshotHost();
        var saved = Advanced(saving, FewTicks);
        var snapshot = WorldSnapshot.Of(saved);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        snapshot.RestoreInto(loaded);

        Assert.That(StateHashOf(loaded), Is.EqualTo(saved.FinalStateHash()));
    }

    private static World Advanced(SnapshotHost host, int ticks)
    {
        var world = host.Build(new TradeModule());
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return world;
    }

    // Every store's hash as it stands, combined the way a hash tick's hashes are (HashTrail): xxHash3 over
    // them in the world's store order, each as its eight little-endian bytes. A world restored from a
    // snapshot has closed no hash tick of its own, so this is how its state is compared with the trail.
    private static ulong StateHashOf(World world)
    {
        var hashes = new byte[world.StoreCount * sizeof(ulong)];
        for (var at = 0; at < world.StoreCount; at++)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(hashes.AsSpan(at * sizeof(ulong)), world.GetStore(at).Hash());
        }

        return XxHash3.HashToUInt64(hashes);
    }
}
