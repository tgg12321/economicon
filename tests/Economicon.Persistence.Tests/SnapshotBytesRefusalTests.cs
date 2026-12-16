// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A snapshot's bytes come out of a save, a replay or another player, which is untrusted input (design
/// section 8): a chunk over the limits the caller passed, a snapshot cut short, a damaged chunk and bytes
/// after its end are each refused with <see cref="ByteFormatException"/> saying where, and nothing is held
/// by what the bytes claim rather than by how many of them there are
/// (work/m2-snapshots/goal.md, "Reading is bounded").
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class SnapshotBytesRefusalTests
{
    /// <summary>A chunk size that splits even a small world into several chunks.</summary>
    private const int SmallChunk = 64;

    /// <summary>A chunk size no world of these tests reaches, so the whole snapshot is one chunk.</summary>
    private const int WholeWorldChunk = 1024;

    private const int MaxChunkBytes = 1 << 20;
    private const int MaxUncompressedBytes = 1 << 24;

    /// <summary>
    /// What a refused read may allocate: its own reader, a decompressor and the refusal's exception,
    /// message and stack trace. Nothing of the size the bytes claim, which is what these tests are for.
    /// </summary>
    private const int BytesARefusedReadMayAllocate = 4 * 1024;

    /// <summary>A count past what any state of these tests could carry, and past the old constant 65,536.</summary>
    private const uint CountPastAnyState = 70_000;

    [Test]
    public void ReadFrom_AChunkStatingMoreUncompressedBytesThanTheLimit_IsRefusedBeforeThatMemoryIsTaken()
    {
        var bytes = BytesOfAWorld(WholeWorldChunk);

        var refusal = Assert.Throws<ByteFormatException>(
            () => WrittenSnapshot.ReadBack(bytes, SmallChunk, MaxUncompressedBytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("holds at most 64 uncompressed bytes"));
            Assert.That(refusal.Message, Does.Contain("At byte 4 of the snapshot"));
            Assert.That(
                Allocation.Measure(1, 1, _ => Refusing(bytes, SmallChunk, MaxUncompressedBytes)),
                Is.LessThan(BytesARefusedReadMayAllocate),
                "the bytes a refused read allocates");
        });
    }

    [Test]
    public void ReadFrom_ASnapshotComingToMoreUncompressedBytesThanTheLimit_IsRefusedBeforeThatMemoryIsTaken()
    {
        var bytes = BytesOfAWorld(SmallChunk);

        // Two chunks' worth of the limit, so the first chunks are read and a later one passes it: the
        // refusal is of the snapshot's total and not of one chunk.
        var refusal = Assert.Throws<ByteFormatException>(
            () => WrittenSnapshot.ReadBack(bytes, MaxChunkBytes, SmallChunk * 2));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("comes to at most 128 uncompressed bytes"));
            Assert.That(
                Allocation.Measure(1, 1, _ => Refusing(bytes, MaxChunkBytes, SmallChunk * 2)),
                Is.LessThan(BytesARefusedReadMayAllocate + (SmallChunk * 2)),
                "the bytes a refused read allocates");
        });
    }

    // A chunk whose header says it holds fewer uncompressed bytes than its compressed bytes really come to:
    // the room taken is what the chunk states, so the decompressor runs out of it and the read is refused
    // rather than growing to what the bytes really hold.
    [Test]
    public void ReadFrom_AChunkHoldingMoreUncompressedBytesThanItStates_IsRefusedWithoutGrowingToThem()
    {
        var bytes = WrittenSnapshot.WithTheNumberAt(
            BytesOfAWorld(WholeWorldChunk),
            WrittenSnapshot.FirstChunkHeader + WrittenSnapshot.UncompressedByteCount,
            SmallChunk);

        var refusal = Assert.Throws<ByteFormatException>(
            () => WrittenSnapshot.ReadBack(bytes, SmallChunk, MaxUncompressedBytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("more than the 64 uncompressed bytes the chunk states"));
            Assert.That(
                Allocation.Measure(1, 1, _ => Refusing(bytes, SmallChunk, MaxUncompressedBytes)),
                Is.LessThan(BytesARefusedReadMayAllocate + SmallChunk),
                "the bytes a refused read allocates");
        });
    }

    [Test]
    public void ReadFrom_ASnapshotCutShort_IsRefusedNamingWhatItRanOutOf()
    {
        var whole = BytesOfAWorld(SmallChunk);

        var refusal = Assert.Throws<ByteFormatException>(
            () => WrittenSnapshot.ReadBack(whole[..(whole.Length - 1)], MaxChunkBytes, MaxUncompressedBytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("the snapshot is cut short"));
            Assert.That(refusal.What, Is.EqualTo("a chunk's header"));
        });
    }

    [Test]
    public void ReadFrom_ASnapshotWithADamagedChunk_IsRefusedNamingThatChunk()
    {
        var bytes = WrittenSnapshot.WithABitFlippedAt(
            BytesOfAWorld(SmallChunk),
            WrittenSnapshot.FirstChunkHeader + WrittenSnapshot.ChunkHeaderBytes);

        var refusal = Assert.Throws<ByteFormatException>(
            () => WrittenSnapshot.ReadBack(bytes, MaxChunkBytes, MaxUncompressedBytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Offset, Is.EqualTo(WrittenSnapshot.FirstChunkHeader), "where the chunk began");
            Assert.That(refusal.What, Does.StartWith("a chunk's"));
        });
    }

    [Test]
    public void ReadFrom_ASnapshotWithBytesAfterItsEnd_IsRefusedNamingItsEnd()
    {
        var whole = BytesOfAWorld(SmallChunk);

        var refusal = Assert.Throws<ByteFormatException>(
            () => WrittenSnapshot.ReadBack([.. whole, 0], MaxChunkBytes, MaxUncompressedBytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("bytes after its end marker"));
            Assert.That(refusal.What, Is.EqualTo("the end of the snapshot"));
        });
    }

    [Test]
    public void ReadFrom_BytesOfAnotherVersion_IsRefusedNamingTheVersion()
    {
        var bytes = WrittenSnapshot.WithTheNumberAt(BytesOfAWorld(SmallChunk), 0, 99);

        var refusal = Assert.Throws<ByteFormatException>(
            () => WrittenSnapshot.ReadBack(bytes, MaxChunkBytes, MaxUncompressedBytes));

        Assert.That(refusal.Message, Does.Contain("a snapshot's version is 2, found 99"));
    }

    /// <summary>
    /// A store directory that disagrees with the stores behind it is refused. A read of one page trusts the
    /// directory and goes straight to the bytes it names, so the full read is where a directory that points
    /// anywhere else has to be caught; the bug this test catches is a reader that takes it on faith.
    /// </summary>
    [Test]
    public void ReadFrom_ASnapshotWhoseDirectoryDisagreesWithItsStores_IsRefusedNamingTheDirectory()
    {
        var uncompressed = WrittenSnapshot.Uncompressed(BytesOfAWorld(SmallChunk));
        BinaryPrimitives.WriteInt64LittleEndian(uncompressed.AsSpan(sizeof(uint)), 7);

        var refusal = Assert.Throws<ByteFormatException>(() => WrittenSnapshot.ReadBack(
            WrittenSnapshot.ChunkedFrom(uncompressed, SmallChunk), MaxChunkBytes, MaxUncompressedBytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("entry 0 of the directory puts store"));
            Assert.That(refusal.What, Is.EqualTo("Snapshot.StoreDirectory"));
        });
    }

    /// <summary>
    /// Every count inside a snapshot's state is held to what the state's own bytes allow, not to a number the
    /// reader keeps for itself (work/m2-saves/goal.md, "Untrusted bytes"). The bug these three tests catch is
    /// a count held to a constant 65,536: it lets a small state claim thousands of entries it cannot carry,
    /// and it would refuse a large world that really has more.
    /// </summary>
    [Test]
    public void ReadFrom_AStoreDirectoryCountPastTheStatesBytes_IsRefusedForWhatTheStateHasRoomFor()
    {
        var uncompressed = WrittenSnapshot.Uncompressed(BytesOfAWorld(SmallChunk));
        var room = (uncompressed.Length - sizeof(uint)) / SnapshotChunks.StoreDirectoryEntryBytes;
        var changed = WrittenSnapshot.WithTheNumberAt(uncompressed, 0, CountPastAnyState);

        var refusal = Assert.Throws<ByteFormatException>(() => WrittenSnapshot.ReadBack(
            WrittenSnapshot.ChunkedFrom(changed, SmallChunk), MaxChunkBytes, MaxUncompressedBytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain($"count {CountPastAnyState} is over the limit of {room}"));
            Assert.That(refusal.What, Is.EqualTo("Snapshot.StoreDirectoryCount (Count)"));
        });
    }

    [Test]
    public void ReadFrom_AnIdTableSectionCountPastTheStatesBytes_IsRefusedForWhatTheStateHasRoomFor()
    {
        var uncompressed = WrittenSnapshot.Uncompressed(BytesOfAWorld(SmallChunk));
        var table = IdTableAt(uncompressed);
        var changed = WrittenSnapshot.WithTheNumberAt(
            uncompressed, table + sizeof(uint), CountPastAnyState);

        var refusal = Assert.Throws<ByteFormatException>(() => WrittenSnapshot.ReadBack(
            WrittenSnapshot.ChunkedFrom(changed, SmallChunk), MaxChunkBytes, MaxUncompressedBytes));

        Assert.Multiple(() =>
        {
            Assert.That(
                refusal!.Message,
                Does.Contain($"count {CountPastAnyState} is over the limit of {uncompressed.Length - table}"));
            Assert.That(refusal.What, Is.EqualTo("IdTable.SectionCount (Count)"));
        });
    }

    [Test]
    public void ReadFrom_AQueuedCommandCountPastTheStatesBytes_IsRefusedForWhatTheStateHasRoomFor()
    {
        var uncompressed = WrittenSnapshot.Uncompressed(BytesOfAWorld(SmallChunk));
        var count = uncompressed.Length - sizeof(uint);
        var changed = WrittenSnapshot.WithTheNumberAt(uncompressed, count, CountPastAnyState);

        var refusal = Assert.Throws<ByteFormatException>(() => WrittenSnapshot.ReadBack(
            WrittenSnapshot.ChunkedFrom(changed, SmallChunk), MaxChunkBytes, MaxUncompressedBytes));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain($"count {CountPastAnyState} is over the limit of 0"));
            Assert.That(refusal.What, Is.EqualTo("Snapshot.QueuedCommandCount (Count)"));
        });
    }

    // Where the ID table begins in a state: the store directory, the tick and the seed are in front of it.
    private static int IdTableAt(byte[] uncompressed) =>
        sizeof(uint)
        + (WrittenSnapshot.StoreDirectoryIn(uncompressed).Length * SnapshotChunks.StoreDirectoryEntryBytes)
        + sizeof(long)
        + sizeof(ulong);

    // The read a measurement runs: it is the refusal that is being measured, so the exception is taken here.
    private static void Refusing(byte[] bytes, int maxChunkBytes, int maxUncompressedBytes)
    {
        try
        {
            _ = WrittenSnapshot.ReadBack(bytes, maxChunkBytes, maxUncompressedBytes);
        }
        catch (ByteFormatException)
        {
            // What the test asserted above; here only the bytes it allocates are of interest.
        }
    }

    private static byte[] BytesOfAWorld(int chunkSizeBytes)
    {
        using var host = new SnapshotHost();
        var world = host.Build(new TradeModule());
        world.Advance();
        return WrittenSnapshot.BytesOf(world, chunkSizeBytes);
    }
}
