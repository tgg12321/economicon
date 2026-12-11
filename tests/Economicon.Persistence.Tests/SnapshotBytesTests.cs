// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A snapshot written as compressed chunks and read back: it restores a world as the snapshot in memory
/// does, whatever chunk size it was written at (work/m2-snapshots/goal.md, "Chunks and compression").
/// </summary>
public class SnapshotBytesTests
{
    private const int FewTicks = 4;

    /// <summary>Chunk sizes that split this world's bytes into one chunk, a few, and many.</summary>
    private const int SmallestChunk = 64;
    private const int MiddlingChunk = 256;
    private const int WholeWorldChunk = 1 << 20;

    [Test]
    [TestCase(SmallestChunk)]
    [TestCase(MiddlingChunk)]
    [TestCase(WholeWorldChunk)]
    public void ReadFrom_WhatWriteToWrote_RestoresAWorldToTheSavedWorldsState(int chunkSizeBytes)
    {
        using var saving = new SnapshotHost();
        var saved = Advanced(saving, FewTicks);
        var bytes = new MemoryStream();
        WorldSnapshot.Of(saved).WriteTo(bytes, chunkSizeBytes);
        bytes.Position = 0;

        var read = SavedWorld.ReadFrom(bytes, MaxChunkBytes, MaxUncompressedBytes);

        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());
        read.RestoreInto(loaded);
        Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(saved.FinalStateHash()));
    }

    /// <summary>The read limits a test passes: room for this world's bytes several times over.</summary>
    private const int MaxChunkBytes = 1 << 20;
    private const int MaxUncompressedBytes = 1 << 24;

    private static World Advanced(SnapshotHost host, int ticks)
    {
        var world = host.Build(new TradeModule());
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return world;
    }
}
