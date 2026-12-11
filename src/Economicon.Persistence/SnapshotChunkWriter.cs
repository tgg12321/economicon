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

    // The limit of the writer the structured parts go through: a world's ID table and one command's header
    // are the longest of them, and 64 KiB is far above both. A longer ID table is refused by the writer,
    // which is the right answer: nothing else in the snapshot's form would hold it either.
    private const int StructuredPartBytes = 64 * 1024;

    private readonly byte[] _chunk;
    private readonly byte[] _compressed;
    private readonly byte[] _header = new byte[SnapshotChunks.ChunkHeaderBytes];
    private readonly ByteWriter _part = new(StructuredPartBytes);

    // Each chunk's hash as its eight little-endian bytes, in chunk order: what the end marker's hash is
    // taken over. Little-endian and not the machine's order, because these bytes are in the save.
    private byte[] _chunkHashes = new byte[FirstChunkHashes * sizeof(ulong)];
    private int _chunkCount;

    // The save being written. Both are of the call to Write and nothing else, which is why a writer is used
    // by one save at a time.
    private Stream _to = Stream.Null;
    private BrotliEncoder _encoder;
    private int _filled;

    internal SnapshotChunkWriter(int chunkBytes)
    {
        _chunk = new byte[chunkBytes];
        _compressed = new byte[SnapshotChunks.CompressedBoundOf(chunkBytes)];
    }

    /// <summary>How many uncompressed bytes each of this writer's chunks holds.</summary>
    internal int ChunkBytes => _chunk.Length;

    /// <summary>Writes <paramref name="snapshot"/> to <paramref name="to"/>.</summary>
    /// <exception cref="ByteFormatException">
    /// A part of the snapshot is longer than the form holds: an ID table over the writer's own limit.
    /// </exception>
    internal void Write(Stream to, WorldSnapshot snapshot)
    {
        _to = to;
        _filled = 0;
        _chunkCount = 0;
        _encoder = new BrotliEncoder(SnapshotChunks.BrotliQuality, SnapshotChunks.BrotliWindow);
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
            _encoder.Dispose();
            _to = Stream.Null;
        }
    }

    // The snapshot's parts, in the order WorldSnapshot's own remarks give them: the tick, the seed, the ID
    // table, every store, then the queued commands.
    private void AppendTheParts(WorldSnapshot snapshot)
    {
        _part.Clear();
        _part.WriteInt64(snapshot.Tick);
        _part.WriteUInt64(snapshot.Seed.Value);
        snapshot.Ids.WriteBytes(_part);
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

    // Bytes into the chunk in hand, emitting it whenever it is full: a store of many chunks' worth is
    // copied through the one chunk buffer and never held compressed in full.
    private void Append(ReadOnlySpan<byte> bytes)
    {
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
        _filled = 0;
    }

    // No uncompressed bytes, the compressor's stream closed, and the hash of every chunk hash in order.
    private void EmitTheEndMarker()
    {
        var closing = Closed();
        BinaryPrimitives.WriteUInt32LittleEndian(_header, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(_header.AsSpan(sizeof(uint)), (uint)closing);
        BinaryPrimitives.WriteUInt64LittleEndian(
            _header.AsSpan(sizeof(uint) + sizeof(uint)),
            StateHash.Of(_chunkHashes.AsSpan(0, _chunkCount * sizeof(ulong))));
        _to.Write(_header);
        _to.Write(_compressed.AsSpan(0, closing));
    }

    // One chunk's bytes through the compressor, then flushed, so the bytes written read back to exactly
    // this chunk's bytes and no later chunk's.
    private int Compressed(ReadOnlySpan<byte> uncompressed)
    {
        var at = 0;
        while (!uncompressed.IsEmpty)
        {
            var status = _encoder.Compress(
                uncompressed, _compressed.AsSpan(at), out var taken, out var written, isFinalBlock: false);
            uncompressed = uncompressed[taken..];
            at += written;
            RefuseACompressorThatStopped(status, taken + written);
        }

        while (true)
        {
            var status = _encoder.Flush(_compressed.AsSpan(at), out var written);
            at += written;
            if (status == OperationStatus.Done)
            {
                return at;
            }

            RefuseACompressorThatStopped(status, written);
        }
    }

    private int Closed()
    {
        var at = 0;
        while (true)
        {
            var status = _encoder.Compress(default, _compressed.AsSpan(at), out _, out var written, isFinalBlock: true);
            at += written;
            if (status == OperationStatus.Done)
            {
                return at;
            }

            RefuseACompressorThatStopped(status, written);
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
