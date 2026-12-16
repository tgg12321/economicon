// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// What stands in front of a snapshot's stores: the directory of where each store's bytes sit, the tick, the
/// seed and the ID table that names the stores. A read of the whole snapshot takes it from the state it has
/// already decompressed; a read of one page takes it from the first chunks alone, and then goes straight to
/// the chunks that store's page sits in (questions.md, Q26).
/// </summary>
/// <remarks>
/// Both reads parse it here, so a snapshot either opens the same way for both or is refused by both in the
/// same words.
/// </remarks>
internal sealed class SnapshotOpening
{
    private SnapshotOpening(
        StoreBytesAt[] directory, long tick, WorldSeed seed, IdTable ids, IdTableSection stores)
    {
        Directory = directory;
        Tick = tick;
        Seed = seed;
        Ids = ids;
        Stores = stores;
    }

    /// <summary>Where each store's bytes sit in the snapshot's uncompressed state, by its dense ID.</summary>
    internal StoreBytesAt[] Directory { get; }

    internal long Tick { get; }

    internal WorldSeed Seed { get; }

    internal IdTable Ids { get; }

    /// <summary>The ID table's store section, which numbers the stores from 0 upwards with no gap.</summary>
    internal IdTableSection Stores { get; }

    internal int StoresAt { get; private init; }

    /// <summary>
    /// The opening read from <paramref name="reader"/>, which stands at the start of a snapshot's state of
    /// <paramref name="byteCount"/> bytes and is left standing at the first store's written mark.
    /// </summary>
    /// <exception cref="ByteFormatException">The bytes are not a snapshot's opening.</exception>
    internal static SnapshotOpening ReadFrom(ref ByteReader reader, int byteCount)
    {
        var directory = ReadTheStoreDirectory(ref reader);
        var tick = reader.ReadInt64("Snapshot.Tick");
        if (tick < 0)
        {
            throw Refused(byteCount, reader.Remaining, "Snapshot.Tick", FormattableString.Invariant(
                $"a world's tick is never negative, found {tick}"));
        }

        var seed = new WorldSeed(reader.ReadUInt64("Snapshot.Seed"));

        // The bytes left of the state, which the caller bounded when it said how large a snapshot it reads:
        // no section and no entry of the table can take fewer than a byte, so nothing past this fits, and a
        // world with more sections than this build ever writes is still read.
        var withinTheStatesBytes = reader.Remaining;
        var ids = IdTable.Read(ref reader, withinTheStatesBytes, withinTheStatesBytes);
        return new SnapshotOpening(
            directory, tick, seed, ids, StoreSectionOf(ids, byteCount, reader.Remaining))
        {
            StoresAt = byteCount - reader.Remaining,
        };
    }

    /// <summary>
    /// The opening read out of <paramref name="index"/> without decompressing the stores behind it: the
    /// directory's own count and first entry say how far the opening reaches, and only the chunks up to
    /// there are decompressed. Null when the snapshot names no store, which leaves no page to read.
    /// </summary>
    /// <exception cref="ByteFormatException">The bytes are not a snapshot's opening.</exception>
    internal static SnapshotOpening? ReadFrom(SnapshotChunkIndex index)
    {
        var count = TheStoreCountIn(index);
        if (count == 0)
        {
            return null;
        }

        var opening = new byte[ThePrefixLengthIn(index, count)];
        index.CopyRange(0, opening);
        var reader = new ByteReader(opening);
        return ReadFrom(ref reader, opening.Length);
    }

    // The byte the refused value ends at, counted from the snapshot's own start: the reader gives what is
    // left of its input and not where it is in it.
    internal static ByteFormatException Refused(int byteCount, int left, string what, string reason) =>
        new(
            FormattableString.Invariant($"At byte {byteCount - left} of the snapshot's state, reading {what}: {reason}."),
            byteCount - left,
            what);

    // The directory in front of everything else: where each store's bytes sit, so a reader after one page
    // can go to the chunks that hold it without reading the stores before it (questions.md, Q26).
    private static StoreBytesAt[] ReadTheStoreDirectory(ref ByteReader reader)
    {
        var room = reader.Remaining / SnapshotChunks.StoreDirectoryEntryBytes;
        var directory = new StoreBytesAt[reader.ReadCount(
            "Snapshot.StoreDirectoryCount", room, SnapshotChunks.StoreDirectoryEntryBytes)];
        for (var at = 0; at < directory.Length; at++)
        {
            var offset = reader.ReadInt64("Snapshot.StoreDirectoryOffset");
            var length = reader.ReadInt32("Snapshot.StoreDirectoryLength");
            directory[at] = new StoreBytesAt(offset, length);
        }

        return directory;
    }

    // The section that names the stores, which must number them from 0 upwards with no gap: that is what
    // lets the stores themselves carry no ID (work/m2-snapshots/questions.md, A2).
    private static IdTableSection StoreSectionOf(IdTable ids, int byteCount, int left)
    {
        if (!ids.TryGetSection(IdTable.StoreSection, out var section) || section is null)
        {
            throw Refused(byteCount, left, "Snapshot.Ids", FormattableString.Invariant(
                $"a snapshot's ID table names its stores in a '{IdTable.StoreSection}' section, and this one has none"));
        }

        for (var at = 0; at < section.Count; at++)
        {
            if (section.DenseIdAt(at) != at)
            {
                throw Refused(byteCount, left, "Snapshot.Ids", FormattableString.Invariant(
                    $"a snapshot numbers its stores from 0 upwards with no gap, and entry {at} of the store section is {section.DenseIdAt(at)}"));
            }
        }

        return section;
    }

    // The directory's count, which a reader of the whole state would have judged against what is left of it:
    // here nothing is decompressed yet, so it is judged against the state's own length instead.
    private static int TheStoreCountIn(SnapshotChunkIndex index)
    {
        var number = new byte[sizeof(uint)];
        index.CopyRange(0, number);
        var count = BinaryPrimitives.ReadUInt32LittleEndian(number);
        var room = (index.UncompressedByteCount - sizeof(uint)) / SnapshotChunks.StoreDirectoryEntryBytes;
        if (count > room)
        {
            throw Refused(0, 0, "Snapshot.StoreDirectoryCount", FormattableString.Invariant(
                $"a snapshot of {index.UncompressedByteCount} bytes has room for {room} store directory entries, and this one states {count}"));
        }

        return (int)count;
    }

    // Where the first store's written mark sits is where the opening ends: the directory, the tick, the seed
    // and the ID table are everything before it.
    private static int ThePrefixLengthIn(SnapshotChunkIndex index, int count)
    {
        var number = new byte[sizeof(long)];
        index.CopyRange(sizeof(uint), number);
        var first = BinaryPrimitives.ReadInt64LittleEndian(number);
        var prefix = first - SnapshotChunks.StoreBytesHeaderBytes;
        var smallest = SnapshotChunks.StoreDirectoryBytesFor(count);
        if (prefix < smallest || prefix > index.UncompressedByteCount)
        {
            throw Refused(sizeof(uint), 0, "Snapshot.StoreDirectoryOffset", FormattableString.Invariant(
                $"the first of {count} stores of a snapshot of {index.UncompressedByteCount} bytes has its bytes at {first}, which puts the directory, the tick, the seed and the ID table in {prefix} bytes"));
        }

        return (int)prefix;
    }
}
