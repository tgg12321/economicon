// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A query over a saved game asks for one store's page, not a whole world, so a snapshot on disk can be
/// indexed by its chunk headers alone and then read a range at a time: only the chunks a range sits in are
/// taken from the file and decompressed (work/m2-queries-watches/questions.md, Q26).
/// </summary>
public class SnapshotRangeTests
{
    private const int MaxChunkBytes = 1 << 20;
    private const int MaxUncompressedBytes = 1 << 24;
    private const int ChunkSizeBytes = 256;
    private const int FewTicks = 4;

    /// <summary>
    /// Indexing walks the headers and nothing else: it seeks past every chunk's compressed bytes rather
    /// than reading them, which is what makes a query cost its own chunks and not the file. The bug it
    /// catches is an index that reads or decompresses the chunks on the way through.
    /// </summary>
    [Test]
    public void Read_OfASnapshotOnDisk_TakesItsVersionAndItsChunkHeadersAndNoChunk()
    {
        var bytes = BytesOfAWorld();
        using var from = new MemoryStream(bytes);
        var index = new SnapshotChunkIndex(from, MaxChunkBytes, MaxUncompressedBytes);

        index.Read();

        Assert.That(
            index.BytesRead,
            Is.EqualTo(SnapshotChunks.VersionBytes + ((index.ChunkCount + 1) * SnapshotChunks.ChunkHeaderBytes)),
            "the version and a header for every chunk and the end marker");
    }

    /// <summary>
    /// A range read gives the same bytes the whole snapshot read gives at the same place, across however
    /// many chunks the range crosses. The bug it catches is a chunk located or copied at the wrong offset,
    /// which gives bytes of a neighbouring store or of the parts in front of the stores.
    /// </summary>
    [Test]
    public void CopyRange_OfTheLastStoresBytes_GivesWhatTheWholeSnapshotGivesThere()
    {
        var bytes = BytesOfAWorld();
        var uncompressed = WrittenSnapshot.Uncompressed(bytes);
        var store = WrittenSnapshot.StoreDirectoryIn(uncompressed)[^1];
        using var from = new MemoryStream(bytes);
        var index = new SnapshotChunkIndex(from, MaxChunkBytes, MaxUncompressedBytes);
        index.Read();
        var range = new byte[store.Length];

        index.CopyRange(store.At, range);

        Assert.That(range, Is.EqualTo(uncompressed[(int)store.At..((int)store.At + store.Length)]));
    }

    /// <summary>
    /// A range read costs the chunks it crosses and not the file: the last store of this world sits in the
    /// last chunks, and reading it leaves most of the snapshot untouched. The bug it catches is a range
    /// read that decompresses from the first chunk to the range rather than going to its own chunks.
    /// </summary>
    [Test]
    public void CopyRange_OfTheLastStoresBytes_ReadsLessOfTheFileThanTheWholeSnapshot()
    {
        var bytes = BytesOfAWorld();
        var uncompressed = WrittenSnapshot.Uncompressed(bytes);
        var store = WrittenSnapshot.StoreDirectoryIn(uncompressed)[^1];
        using var from = new MemoryStream(bytes);
        var index = new SnapshotChunkIndex(from, MaxChunkBytes, MaxUncompressedBytes);
        index.Read();
        var headers = index.BytesRead;

        index.CopyRange(store.At, new byte[store.Length]);

        Assert.That(index.BytesRead - headers, Is.LessThan(bytes.Length / 2), "the compressed bytes it took");
    }

    /// <summary>
    /// A damaged chunk is refused when a range read reaches it, as it is on a whole read: the hash a chunk
    /// carries is checked over the bytes it gave back. The bug it catches is a range read that trusts the
    /// bytes because the index already walked the headers.
    /// </summary>
    [Test]
    public void CopyRange_OverADamagedChunk_IsRefusedNamingTheChunksBytes()
    {
        var bytes = BytesOfAWorld();
        var firstChunk = WrittenSnapshot.ChunkAt(bytes, 0);
        using var from = new MemoryStream(WrittenSnapshot.WithABitFlippedAt(bytes, firstChunk.At));
        var index = new SnapshotChunkIndex(from, MaxChunkBytes, MaxUncompressedBytes);
        index.Read();

        var refusal = Assert.Throws<ByteFormatException>(() => index.CopyRange(0, new byte[8]));

        Assert.That(refusal.What, Does.StartWith("a chunk's"));
    }

    private static byte[] BytesOfAWorld()
    {
        using var host = new SnapshotHost();
        var world = host.Build(new TradeModule());
        for (var tick = 0; tick < FewTicks; tick++)
        {
            world.Advance();
        }

        return WrittenSnapshot.BytesOf(world, ChunkSizeBytes);
    }
}
