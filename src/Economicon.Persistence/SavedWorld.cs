// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// A saved world read back from the bytes a <see cref="WorldSnapshot"/> was written as: the same state a
/// snapshot in memory holds, so it restores a world exactly as that snapshot does
/// (<see cref="WorldSnapshot.WriteTo(System.IO.Stream, int)"/>).
/// </summary>
/// <remarks>
/// The bytes may come from anyone - a save, a replay, another player - so reading one is bounded by the
/// limits its caller passes and every rule of the form is checked: whatever the bytes are, the result is a
/// saved world or a <see cref="ByteFormatException"/> saying where they went wrong (design section 8).
/// </remarks>
public sealed class SavedWorld : ISavedWorldState
{
    // What a count of commands is judged against, so a count no input could really hold is refused before
    // anything is made for it. A session chunk writes its commands the same way and shares the number.
    private const int SmallestCommandBytes = SaveFormat.SmallestCommandBytes;

    private readonly byte[] _bytes;
    private readonly int _byteCount;
    private readonly SavedStore[] _stores;
    private readonly SnapshotCommand[] _commands;
    private readonly int[] _chunkByteCounts;

    private SavedWorld(
        byte[] bytes,
        int byteCount,
        int[] chunkByteCounts,
        long tick,
        WorldSeed seed,
        IdTable ids,
        SavedStore[] stores,
        SnapshotCommand[] commands)
    {
        _bytes = bytes;
        _byteCount = byteCount;
        _chunkByteCounts = chunkByteCounts;
        _stores = stores;
        _commands = commands;
        Tick = tick;
        Seed = seed;
        Ids = ids;
    }

    /// <summary>The number of the tick the saved world would have run next.</summary>
    public long Tick { get; }

    /// <summary>The saved world's random root.</summary>
    public WorldSeed Seed { get; }

    /// <summary>
    /// The table that maps the dense integers the snapshot's bytes use back to <c>pack:name</c>: its store
    /// section is what names the stores the snapshot holds (design sections 4.3 and 6).
    /// </summary>
    public IdTable Ids { get; }

    /// <summary>How many stores the saved world holds.</summary>
    public int StoreCount => _stores.Length;

    /// <summary>How many commands were queued for ticks the saved world had not run.</summary>
    public int QueuedCommandCount => _commands.Length;

    /// <summary>
    /// Reads a saved world from <paramref name="from"/>, which stands at the snapshot's version.
    /// </summary>
    /// <param name="from">The bytes, which may come from anyone.</param>
    /// <param name="maxChunkBytes">The most uncompressed bytes the caller accepts in one chunk.</param>
    /// <param name="maxUncompressedBytes">The most uncompressed bytes the caller accepts in the snapshot.</param>
    /// <exception cref="ArgumentNullException"><paramref name="from"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="maxChunkBytes"/> is not a chunk size a snapshot can be written at, or
    /// <paramref name="maxUncompressedBytes"/> is negative or longer than an array can be.
    /// </exception>
    /// <exception cref="ByteFormatException">The bytes are not a snapshot of this form.</exception>
    public static SavedWorld ReadFrom(Stream from, int maxChunkBytes, int maxUncompressedBytes)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChunkBytes, SnapshotChunks.SmallestChunkBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxChunkBytes, SnapshotChunks.LargestChunkBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maxUncompressedBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxUncompressedBytes, Array.MaxLength);

        var chunks = new SnapshotChunkReader(from, maxChunkBytes, maxUncompressedBytes);
        chunks.Read();
        return Parsed(chunks.Bytes, chunks.ByteCount, chunks.ChunkByteCounts);
    }

    /// <summary>
    /// Restores <paramref name="world"/> from this saved world, as the snapshot it was written from would
    /// (<see cref="World.Restore(ISavedWorldState)"/>): refused without changing anything when the world's stores are not
    /// the saved world's.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ByteFormatException">
    /// The world's stores or its random root are not the saved world's, naming what differs.
    /// </exception>
    /// <exception cref="InvalidOperationException">A tick of the world is running.</exception>
    public void RestoreInto(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Restore(this);
    }

    /// <summary>
    /// What the snapshot holds, for a host or an agent to look at without restoring it: its tick, every
    /// store by <c>pack:name</c> with its byte count and hash, the ID table and the chunks it was written
    /// as. The hashes are taken over the stores' uncompressed bytes, so asking costs the work of hashing a
    /// world.
    /// </summary>
    public SnapshotSummary Summary()
    {
        var hashes = new ulong[_stores.Length];
        for (var at = 0; at < hashes.Length; at++)
        {
            hashes[at] = StateHash.Of(BytesOf(at));
        }

        return new SnapshotSummary(Tick, Ids, _stores, hashes, _chunkByteCounts, _byteCount);
    }

    /// <summary>
    /// The command that applies <paramref name="index"/>th: by target tick, then player slot, then
    /// sequence, as the saved world's queue held them.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="QueuedCommandCount"/>.
    /// </exception>
    public Command GetQueuedCommand(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _commands.Length);
        ref readonly var queued = ref _commands[index];
        return new Command(
            queued.Type,
            queued.PlayerSlot,
            queued.TargetTick,
            queued.Sequence,
            _bytes.AsSpan(queued.PayloadOffset, queued.PayloadLength));
    }

    IdTableSection? ISavedWorldState.ContentNames =>
        Ids.TryGetSection(IdTable.ContentSection, out var content) ? content : null;

    NamespacedId ISavedWorldState.StoreIdAt(int index) => _stores[index].Id;

    ReadOnlySpan<byte> ISavedWorldState.StoreBytesAt(int index) => BytesOf(index);

    bool ISavedWorldState.StoreWrittenMarkAt(int index) => _stores[index].WrittenSinceItsLastHash;

    private ReadOnlySpan<byte> BytesOf(int index) => _bytes.AsSpan(_stores[index].Offset, _stores[index].Length);

    // The snapshot's own parts, in the order SnapshotChunkWriter wrote them.
    private static SavedWorld Parsed(byte[] bytes, int byteCount, int[] chunkByteCounts)
    {
        var reader = new ByteReader(bytes.AsSpan(0, byteCount));
        var opening = SnapshotOpening.ReadFrom(ref reader, byteCount);
        var stores = ReadTheStores(ref reader, byteCount, opening.Stores);
        CheckTheStoreDirectory(opening.Directory, stores, byteCount, reader.Remaining);
        var commands = ReadTheCommands(ref reader, byteCount);
        reader.ExpectEnd();
        return new SavedWorld(
            bytes, byteCount, chunkByteCounts, opening.Tick, opening.Seed, opening.Ids, stores, commands);
    }

    // The directory is what a partial read trusts, so a snapshot read in full holds it to the stores it
    // actually carries: a directory that disagrees with them would send such a read at the wrong bytes.
    private static void CheckTheStoreDirectory(StoreBytesAt[] directory, SavedStore[] stores, int byteCount, int left)
    {
        if (directory.Length != stores.Length)
        {
            throw SnapshotOpening.Refused(byteCount, left, "Snapshot.StoreDirectory", FormattableString.Invariant(
                $"a snapshot's directory has an entry for each of its stores, and this one has {directory.Length} for {stores.Length} stores"));
        }

        for (var at = 0; at < directory.Length; at++)
        {
            if (directory[at].At != stores[at].Offset || directory[at].Length != stores[at].Length)
            {
                throw SnapshotOpening.Refused(byteCount, left, "Snapshot.StoreDirectory", FormattableString.Invariant(
                    $"entry {at} of the directory puts store '{stores[at].Id}' at byte {directory[at].At} over {directory[at].Length} bytes, and it was read at byte {stores[at].Offset} over {stores[at].Length}"));
            }
        }
    }

    // Check only the queried header so a page does not decompress other stores' chunks.
    internal static bool StoreDirectoryIsChecked(SnapshotChunkIndex index, SnapshotOpening opening, int dense)
    {
        if (!StoreDirectoryIsContiguous(opening, index.UncompressedByteCount))
        {
            return false;
        }

        var store = opening.Directory[dense];
        Span<byte> header = stackalloc byte[SnapshotChunks.StoreBytesHeaderBytes];
        index.CopyRange(store.At - header.Length, header);
        return header[0] <= 1
            && BinaryPrimitives.ReadUInt32LittleEndian(header[sizeof(byte)..]) == store.Length;
    }

    private static bool StoreDirectoryIsContiguous(SnapshotOpening opening, long byteCount)
    {
        if (opening.Directory.Length != opening.Stores.Count)
        {
            return false;
        }

        long at = opening.StoresAt;
        foreach (var store in opening.Directory)
        {
            at += SnapshotChunks.StoreBytesHeaderBytes;
            if (store.At != at || store.Length < 0 || at > byteCount || store.Length > byteCount - at)
            {
                return false;
            }

            at += store.Length;
        }

        return true;
    }

    private static SavedStore[] ReadTheStores(ref ByteReader reader, int byteCount, IdTableSection section)
    {
        var stores = new SavedStore[section.Count];
        for (var at = 0; at < stores.Length; at++)
        {
            var mark = reader.ReadBool("Snapshot.StoreWrittenMark");
            var store = reader.ReadBlock("Snapshot.StoreBytes", byteCount);
            stores[at] = new SavedStore(
                section.NameAt(at), byteCount - reader.Remaining - store.Length, store.Length, mark);
        }

        return stores;
    }

    private static SnapshotCommand[] ReadTheCommands(ref ByteReader reader, int byteCount)
    {
        // What the bytes left of the state have room for, rather than a number of this build's own: the
        // caller already said how large a snapshot it reads, and that is what bounds the queue.
        var room = reader.Remaining / SmallestCommandBytes;
        var commands = new SnapshotCommand[reader.ReadCount(
            "Snapshot.QueuedCommandCount", room, SmallestCommandBytes)];
        for (var at = 0; at < commands.Length; at++)
        {
            var type = reader.ReadNamespacedId("Snapshot.CommandType");
            var slot = reader.ReadInt32("Snapshot.CommandPlayerSlot");
            var targetTick = reader.ReadInt64("Snapshot.CommandTargetTick");
            var sequence = reader.ReadInt64("Snapshot.CommandSequence");
            var payload = reader.ReadBlock("Snapshot.CommandPayload", byteCount);
            commands[at] = new SnapshotCommand
            {
                Type = type,
                PlayerSlot = slot,
                TargetTick = targetTick,
                Sequence = sequence,
                PayloadOffset = byteCount - reader.Remaining - payload.Length,
                PayloadLength = payload.Length,
            };
        }

        return commands;
    }
}
