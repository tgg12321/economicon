// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// Writes a <see cref="WorldSnapshot"/> to a stream as <see cref="SnapshotChunks"/>: the version, the
/// snapshot's parts split into chunks of one size and compressed, and the end marker. It keeps its buffers
/// between saves, so a save after the first allocates only its compressor.
/// </summary>
internal sealed class SnapshotChunkWriter
{
    // How many chunk hashes there is room for before the first save grows the array: a 256 KiB chunk and
    // this many is 16 MiB of snapshot, past which the array doubles once a save until it fits.
    private const int FirstChunkHashes = 64;

    private readonly byte[] _chunk;
    private readonly byte[] _compressed;
    private readonly byte[] _header = new byte[SnapshotChunks.ChunkHeaderBytes];
    // The structured parts - the tick, the seed, the ID table, a store's mark and length, a command's
    // header - go through one writer, reused and cleared between them. Its limit is the longest buffer
    // there can be, because what it holds is the world's own and not input from anywhere: it grows to what
    // this world's ID table takes on the first save and never again.
    private readonly ByteWriter _part = new(Array.MaxLength);
    // The store directory, built in its own writer because the parts in front of the stores have to be
    // written first for their byte count, and the directory goes out before them.
    private readonly ByteWriter _directory = new(Array.MaxLength);

    // Each chunk's hash as its eight little-endian bytes, in chunk order: what the end marker's hash is
    // taken over. Little-endian and not the machine's order, because these bytes are in the save.
    private byte[] _chunkHashes = new byte[FirstChunkHashes * sizeof(ulong)];
    private int _chunkCount;

    // The save being written. All of these are of the call to Write and nothing else, which is why a writer
    // is used by one save at a time.
    private Stream _to = Stream.Null;
    private int _filled;
    private SaveProgressCounter _progress = new();

    // The pass over the snapshot's parts that counts its bytes rather than writing them, which is how a
    // save's total is known before its first chunk goes out.
    private bool _measuring;
    private long _measured;

    internal SnapshotChunkWriter(int chunkBytes)
    {
        _chunk = new byte[chunkBytes];
        _compressed = new byte[SnapshotChunks.CompressedBoundOf(chunkBytes)];
    }

    /// <summary>How many uncompressed bytes each of this writer's chunks holds.</summary>
    internal int ChunkBytes => _chunk.Length;

    /// <summary>
    /// Writes <paramref name="snapshot"/> to <paramref name="to"/>, counting what it has written into
    /// <paramref name="progress"/> as each chunk goes out.
    /// </summary>
    internal void Write(Stream to, WorldSnapshot snapshot, SaveProgressCounter progress)
    {
        _progress = progress;
        var totalBytes = BytesOf(snapshot);

        // A chunk goes out when it is full and whatever is left goes out at the end, so the snapshot's bytes
        // and this writer's chunk size say how many chunks there will be before the first one is written.
        progress.Starts(totalBytes, (int)((totalBytes + _chunk.Length - 1) / _chunk.Length));
        _to = to;
        _filled = 0;
        _chunkCount = 0;
        try
        {
            BinaryPrimitives.WriteUInt32LittleEndian(_header, SnapshotChunks.FormVersion);
            to.Write(_header.AsSpan(0, SnapshotChunks.VersionBytes));
            AppendTheParts(snapshot);
            EmitWhatIsFilled();
            EmitTheEndMarker();
        }
        finally
        {
            _to = Stream.Null;
        }
    }

    // The snapshot's own uncompressed byte count: the parts appended once more, counted and not written.
    // One pass over the structure and none over the bytes, because a store's bytes are counted by their
    // length; what it costs is the ID table and the command headers written into the part writer twice.
    private long BytesOf(WorldSnapshot snapshot)
    {
        _measured = 0;
        _measuring = true;
        try
        {
            AppendTheParts(snapshot);
        }
        finally
        {
            _measuring = false;
        }

        return _measured;
    }

    // The snapshot's parts, in the order WorldSnapshot's own remarks give them: the store directory, the
    // tick, the seed, the ID table, every store, then the queued commands.
    private void AppendTheParts(WorldSnapshot snapshot)
    {
        _part.Clear();
        _part.WriteInt64(snapshot.Tick);
        _part.WriteUInt64(snapshot.Seed.Value);
        snapshot.Ids.WriteBytes(_part);
        Append(TheStoreDirectoryOf(snapshot, _part.Written.Length));
        Append(_part.Written);

        // The store's ID is in the ID table's store section, under this store's place in the world's own
        // store order, so the stores themselves carry only their mark and their bytes.
        for (var at = 0; at < snapshot.StoreCount; at++)
        {
            var store = snapshot.GetStore(at);
            _part.Clear();
            _part.WriteBool(store.WrittenSinceItsLastHash);
            _part.WriteCount(store.Bytes.Length);
            Append(_part.Written);
            Append(store.Bytes);
        }

        _part.Clear();
        _part.WriteCount(snapshot.QueuedCommandCount);
        Append(_part.Written);
        for (var at = 0; at < snapshot.QueuedCommandCount; at++)
        {
            var command = snapshot.GetQueuedCommand(at);
            _part.Clear();
            _part.WriteNamespacedId(command.Type);
            _part.WriteInt32(command.PlayerSlot);
            _part.WriteInt64(command.TargetTick);
            _part.WriteInt64(command.Sequence);
            _part.WriteCount(command.Payload.Length);
            Append(_part.Written);
            Append(command.Payload);
        }
    }

    // Where each store's bytes will sit in the snapshot's uncompressed bytes: the directory itself, then
    // the parts in front of the stores, then each store's mark and length before its bytes.
    private ReadOnlySpan<byte> TheStoreDirectoryOf(WorldSnapshot snapshot, int bytesBeforeTheStores)
    {
        _directory.Clear();
        _directory.WriteCount(snapshot.StoreCount);
        long at = SnapshotChunks.StoreDirectoryBytesFor(snapshot.StoreCount) + bytesBeforeTheStores;
        for (var store = 0; store < snapshot.StoreCount; store++)
        {
            var length = snapshot.GetStore(store).Bytes.Length;
            at += SnapshotChunks.StoreBytesHeaderBytes;
            _directory.WriteInt64(at);
            _directory.WriteInt32(length);
            at += length;
        }

        return _directory.Written;
    }

    // Bytes into the chunk in hand, emitting it whenever it is full: a store of many chunks' worth is
    // copied through the one chunk buffer and never held compressed in full.
    private void Append(ReadOnlySpan<byte> bytes)
    {
        if (_measuring)
        {
            _measured += bytes.Length;
            return;
        }

        while (!bytes.IsEmpty)
        {
            var room = int.Min(_chunk.Length - _filled, bytes.Length);
            bytes[..room].CopyTo(_chunk.AsSpan(_filled));
            _filled += room;
            bytes = bytes[room..];
            if (_filled == _chunk.Length)
            {
                EmitWhatIsFilled();
            }
        }
    }

    private void EmitWhatIsFilled()
    {
        if (_filled == 0)
        {
            return;
        }

        var uncompressed = _chunk.AsSpan(0, _filled);
        var hash = StateHash.Of(uncompressed);
        var compressed = Compressed(uncompressed);
        BinaryPrimitives.WriteUInt32LittleEndian(_header, (uint)_filled);
        BinaryPrimitives.WriteUInt32LittleEndian(_header.AsSpan(sizeof(uint)), (uint)compressed);
        BinaryPrimitives.WriteUInt64LittleEndian(_header.AsSpan(sizeof(uint) + sizeof(uint)), hash);
        _to.Write(_header);
        _to.Write(_compressed.AsSpan(0, compressed));

        if (_chunkCount * sizeof(ulong) == _chunkHashes.Length)
        {
            Array.Resize(ref _chunkHashes, checked(_chunkHashes.Length * 2));
        }

        BinaryPrimitives.WriteUInt64LittleEndian(_chunkHashes.AsSpan(_chunkCount * sizeof(ulong)), hash);
        _chunkCount++;
        _progress.DidAChunk(_filled);
        _filled = 0;
    }

    // No uncompressed bytes, no compressed bytes, and the hash of every chunk hash in order: each chunk
    // closed its own compressor, so the marker has no stream left to close.
    private void EmitTheEndMarker()
    {
        BinaryPrimitives.WriteUInt32LittleEndian(_header, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(_header.AsSpan(sizeof(uint)), 0);
        BinaryPrimitives.WriteUInt64LittleEndian(
            _header.AsSpan(sizeof(uint) + sizeof(uint)),
            StateHash.Of(_chunkHashes.AsSpan(0, _chunkCount * sizeof(ulong))));
        _to.Write(_header);
    }

    // One chunk's bytes through a compressor of its own, closed with the chunk, so the bytes written read
    // back on their own without any chunk before them (questions.md, Q26).
    private int Compressed(ReadOnlySpan<byte> uncompressed)
    {
        var encoder = new BrotliEncoder(SnapshotChunks.BrotliQuality, SnapshotChunks.BrotliWindow);
        using (encoder)
        {
            var at = 0;
            while (true)
            {
                var status = encoder.Compress(
                    uncompressed, _compressed.AsSpan(at), out var taken, out var written, isFinalBlock: true);
                uncompressed = uncompressed[taken..];
                at += written;
                if (status == OperationStatus.Done)
                {
                    return at;
                }

                RefuseACompressorThatStopped(status, taken + written);
            }
        }
    }

    // The compressed buffer is a chunk's own bound (SnapshotChunks.CompressedBoundOf), so the compressor
    // always has room and getting nowhere can only mean the runtime's compressor has changed under us.
    private static void RefuseACompressorThatStopped(OperationStatus status, int moved)
    {
        if (moved == 0 && status != OperationStatus.Done)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"Compressing a snapshot chunk got nowhere and gave '{status}', with room for every byte a chunk of this size can come to."));
        }
    }
}
