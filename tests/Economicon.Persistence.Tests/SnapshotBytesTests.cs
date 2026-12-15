// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.IO.Compression;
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

    /// <summary>
    /// Every chunk is compressed on its own, so a reader that wants one store's bytes decodes the chunks
    /// they sit in and no others (questions.md, Q26's answer). The bug it catches is one compressor driven
    /// across the chunks and only flushed between them, which makes every chunk depend on the whole stream
    /// before it: chunk 1 then comes back as invalid data.
    /// </summary>
    [Test]
    public void WriteTo_AChunkAfterTheFirst_DecompressesOnItsOwn()
    {
        using var host = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(host, FewTicks), MiddlingChunk);
        var chunk = WrittenSnapshot.ChunkAt(bytes, 1);
        var into = new byte[chunk.UncompressedBytes];
        var decoder = new BrotliDecoder();

        using (decoder)
        {
            var status = decoder.Decompress(
                bytes.AsSpan(chunk.At, chunk.CompressedBytes), into, out var taken, out var written);

            Assert.Multiple(() =>
            {
                Assert.That(status, Is.EqualTo(OperationStatus.Done));
                Assert.That(taken, Is.EqualTo(chunk.CompressedBytes));
                Assert.That(written, Is.EqualTo(chunk.UncompressedBytes));
            });
        }
    }

    /// <summary>
    /// A snapshot's own bytes open with a directory saying where each store's byte form sits in them, which
    /// is what lets a reader take one store's page out of the chunks it sits in without walking the stores
    /// before it (questions.md, Q26's answer). The bug it catches is a directory whose offsets or lengths are
    /// off by a store's mark, its length or the directory's own bytes: the bytes an entry points at then hash
    /// to something other than that store's hash.
    /// </summary>
    [Test]
    public void WriteTo_ASnapshotsBytes_OpenWithADirectoryOfWhereEachStoresBytesSit()
    {
        using var host = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(host, FewTicks), MiddlingChunk);
        var summary = WrittenSnapshot.ReadBack(bytes, MaxChunkBytes, MaxUncompressedBytes).Summary();
        var uncompressed = WrittenSnapshot.Uncompressed(bytes);

        var entries = WrittenSnapshot.StoreDirectoryIn(uncompressed);

        Assert.That(
            DirectoryLines(entries, uncompressed),
            Is.EqualTo(StoreBytesLines(summary)),
            "every store's byte count and the hash of the bytes the directory points at");
    }

    /// <summary>
    /// What a host or an agent can see of a snapshot without restoring it. The bug it catches is a summary
    /// that reports the chunked form rather than the world: a store's compressed size in place of its own,
    /// a hash over compressed bytes, or a chunk count that does not match the bytes that were written.
    /// </summary>
    [Test]
    public void Summary_OfASnapshotReadBack_NamesItsTickItsStoresItsIdTableAndItsChunks()
    {
        using var host = new SnapshotHost();
        var saved = Advanced(host, FewTicks);
        var bytes = WrittenSnapshot.BytesOf(saved, MiddlingChunk);

        var summary = WrittenSnapshot.ReadBack(bytes, MaxChunkBytes, MaxUncompressedBytes).Summary();

        Assert.Multiple(() =>
        {
            Assert.That(summary.Tick, Is.EqualTo(saved.Tick), "the tick");
            Assert.That(StoreLines(summary), Is.EqualTo(WorldLook.LinesOfTheStores(saved)), "every store");
            Assert.That(SectionLines(summary), Is.EqualTo(new[] { "engine:stores " + saved.StoreCount }), "the ID table");
            Assert.That(
                summary.ChunkCount,
                Is.EqualTo(((summary.UncompressedByteCount - 1) / MiddlingChunk) + 1),
                "a chunk for every chunk size of the snapshot's bytes");
            Assert.That(summary.ChunkCount, Is.GreaterThan(1), "this world's bytes take more than one chunk");
            Assert.That(
                bytes.Length - ChunkBytes(summary) - Framing(summary.ChunkCount),
                Is.Zero,
                "the bytes written are the chunks and the form's own framing, and nothing besides");
        });
    }

    /// <summary>The read limits a test passes: room for this world's bytes several times over.</summary>
    private const int MaxChunkBytes = 1 << 20;
    private const int MaxUncompressedBytes = 1 << 24;

    private static string[] StoreLines(SnapshotSummary summary)
    {
        var lines = new string[summary.StoreCount];
        for (var at = 0; at < lines.Length; at++)
        {
            lines[at] = WorldLook.Line(summary.StoreIdAt(at), summary.StoreByteCountAt(at), summary.StoreHashAt(at));
        }

        return lines;
    }

    private static string[] DirectoryLines((long At, int Length)[] entries, byte[] uncompressed)
    {
        var lines = new string[entries.Length];
        for (var at = 0; at < lines.Length; at++)
        {
            var hash = StateHash.Of(uncompressed.AsSpan((int)entries[at].At, entries[at].Length));
            lines[at] = FormattableString.Invariant($"{entries[at].Length} bytes, hash {hash:x16}");
        }

        return lines;
    }

    private static string[] StoreBytesLines(SnapshotSummary summary)
    {
        var lines = new string[summary.StoreCount];
        for (var at = 0; at < lines.Length; at++)
        {
            lines[at] = FormattableString.Invariant(
                $"{summary.StoreByteCountAt(at)} bytes, hash {summary.StoreHashAt(at):x16}");
        }

        return lines;
    }

    private static string[] SectionLines(SnapshotSummary summary)
    {
        var lines = new string[summary.Ids.SectionCount];
        for (var at = 0; at < lines.Length; at++)
        {
            var section = summary.Ids.SectionAt(at);
            lines[at] = section.Id + " " + section.Count.ToString(CultureInfo.InvariantCulture);
        }

        return lines;
    }

    private static int ChunkBytes(SnapshotSummary summary)
    {
        var bytes = 0;
        for (var chunk = 0; chunk < summary.ChunkCount; chunk++)
        {
            bytes += summary.ChunkByteCountAt(chunk);
        }

        return bytes;
    }

    // What the form puts around the chunks: the version, a header for each chunk and one for the end marker.
    private static int Framing(int chunks) => sizeof(uint) + ((chunks + 1) * WrittenSnapshot.ChunkHeaderBytes);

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
