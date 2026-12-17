// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// A snapshot on disk read a range at a time. Where <see cref="SnapshotChunkReader"/> gives back every byte
/// of it, this walks the chunk headers alone, seeking past the compressed bytes without decompressing any of
/// them, and then takes only the chunks a range falls in. A query over a saved game asks for one store's
/// page, so it reads a few chunks instead of the whole file (work/m2-queries-watches/questions.md, Q26).
/// </summary>
/// <remarks>
/// The stream has to be seekable, which a file is, and every count a chunk states is held to the caller's
/// limits as the whole read holds them: the bytes come from a save, a replay or another player.
/// </remarks>
internal sealed class SnapshotChunkIndex
{
    private readonly Stream _from;
    private readonly int _maxChunkBytes;
    private readonly int _maxUncompressedBytes;
    private readonly byte[] _header = new byte[SnapshotChunks.ChunkHeaderBytes];

    // Where the snapshot starts in the stream and where it ends, so a seek past a chunk can be held to the
    // bytes really there without reading them.
    private readonly long _start;
    private readonly long _end;

    private IndexedChunk[] _chunks = [];
    private byte[] _chunkHashes = [];
    private byte[] _compressed = [];
    private byte[] _chunk = [];
    private int _chunkCount;

    // Where the next byte comes from, counted from the snapshot's start, so a refusal says where.
    private long _at;

    internal SnapshotChunkIndex(Stream from, int maxChunkBytes, int maxUncompressedBytes)
    {
        _from = from;
        _maxChunkBytes = maxChunkBytes;
        _maxUncompressedBytes = maxUncompressedBytes;
        _start = from.Position;
        _end = from.Length;
    }

    /// <summary>How many chunks the snapshot holds, not counting its end marker.</summary>
    internal int ChunkCount => _chunkCount;

    /// <summary>How many uncompressed bytes the chunks come to together.</summary>
    internal long UncompressedByteCount { get; private set; }

    /// <summary>
    /// How many bytes have been taken from the stream: the headers, and the compressed bytes of the chunks a
    /// range asked for. What was seeked past was never read, so a query can show how little of a save it
    /// touched (the visibility rule).
    /// </summary>
    internal long BytesRead { get; private set; }

    /// <summary>Reads the version and every chunk's header, and checks the end marker.</summary>
    /// <exception cref="ByteFormatException">The bytes are not a snapshot of this form.</exception>
    internal void Read()
    {
        RefuseAVersionThatIsNotOurs();
        while (true)
        {
            var began = _at;
            var header = TakeExactly(_header, "a chunk's header");
            var uncompressedBytes = BinaryPrimitives.ReadUInt32LittleEndian(header);
            var compressedBytes = BinaryPrimitives.ReadUInt32LittleEndian(header[sizeof(uint)..]);
            var hash = BinaryPrimitives.ReadUInt64LittleEndian(header[(sizeof(uint) + sizeof(uint))..]);
            if (uncompressedBytes == 0)
            {
                CheckTheEndMarker(began, compressedBytes, hash);
                break;
            }

            NoteOneChunk(began, uncompressedBytes, compressedBytes, hash);
        }

        RefuseBytesAfterTheEnd();
    }

    /// <summary>
    /// The <paramref name="into"/>.Length uncompressed bytes of the snapshot that start at
    /// <paramref name="at"/>, taking and decompressing only the chunks they fall in.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The range passes the snapshot's bytes, or a chunk it falls in is damaged.
    /// </exception>
    internal void CopyRange(long at, Span<byte> into)
    {
        RefuseARangeOutsideTheSnapshot(at, into.Length);
        var chunk = ChunkHolding(at);
        while (!into.IsEmpty)
        {
            var held = _chunks[chunk];
            TakeTheChunk(held);
            var from = (int)(at - held.UncompressedAt);
            var room = int.Min(held.UncompressedBytes - from, into.Length);
            _chunk.AsSpan(from, room).CopyTo(into);
            into = into[room..];
            at += room;
            chunk++;
        }
    }

    private void RefuseAVersionThatIsNotOurs()
    {
        var began = _at;
        var version = BinaryPrimitives.ReadUInt32LittleEndian(
            TakeExactly(_header.AsSpan(0, SnapshotChunks.VersionBytes), "the snapshot's version"));
        if (version != SnapshotChunks.FormVersion)
        {
            throw SnapshotChunkBytes.Refused(began, "the snapshot's version", FormattableString.Invariant(
                $"a snapshot's version is {SnapshotChunks.FormVersion}, found {version}"));
        }
    }

    // The chunk's bounds are judged here, where the whole read judges them, so that a snapshot this index
    // accepts is one the whole read accepts too. Its bytes are seeked past rather than read.
    private void NoteOneChunk(long began, uint uncompressedBytes, uint compressedBytes, ulong hash)
    {
        SnapshotChunkBytes.CheckTheCounts(
            began, uncompressedBytes, compressedBytes, _maxChunkBytes, _maxUncompressedBytes, UncompressedByteCount);
        RoomForOneMoreChunk();
        _chunks[_chunkCount] = new IndexedChunk(
            _at, (int)compressedBytes, (int)uncompressedBytes, hash, UncompressedByteCount);
        BinaryPrimitives.WriteUInt64LittleEndian(_chunkHashes.AsSpan(_chunkCount * sizeof(ulong)), hash);
        _chunkCount++;
        UncompressedByteCount += uncompressedBytes;
        SeekPast(began, compressedBytes);
    }

    // The end marker carries the hash of every chunk hash in order, which is the only thing that catches a
    // chunk dropped, repeated or out of order: each chunk on its own is whole either way.
    private void CheckTheEndMarker(long began, uint compressedBytes, ulong hash)
    {
        if (compressedBytes != 0)
        {
            throw SnapshotChunkBytes.Refused(
                began, "the end marker's compressed byte count", FormattableString.Invariant(
                    $"a snapshot's end marker carries no compressed bytes, and this one states {compressedBytes}"));
        }

        var chunks = StateHash.Of(_chunkHashes.AsSpan(0, _chunkCount * sizeof(ulong)));
        if (chunks != hash)
        {
            throw SnapshotChunkBytes.Refused(began, "the end marker's hash", FormattableString.Invariant(
                $"the {_chunkCount} chunks read do not hash to the number it carries, so a chunk is missing, repeated or out of its order"));
        }
    }

    private void RefuseBytesAfterTheEnd()
    {
        if (_start + _at != _end)
        {
            throw SnapshotChunkBytes.Refused(
                _at, "the end of the snapshot", "there are bytes after its end marker");
        }
    }

    private void RefuseARangeOutsideTheSnapshot(long at, int length)
    {
        if (at < 0 || length > UncompressedByteCount - at)
        {
            throw SnapshotChunkBytes.Refused(at, "a range of the snapshot", FormattableString.Invariant(
                $"{length} bytes at byte {at} pass the {UncompressedByteCount} uncompressed bytes it holds"));
        }
    }

    // The chunk that holds the uncompressed byte at <paramref name="at"/>: the last one that starts at or
    // before it. Found by search rather than by division, so no chunk has to be a particular size.
    private int ChunkHolding(long at)
    {
        var low = 0;
        var high = _chunkCount - 1;
        while (low < high)
        {
            var middle = low + ((high - low + 1) / 2);
            if (_chunks[middle].UncompressedAt > at)
            {
                high = middle - 1;
            }
            else
            {
                low = middle;
            }
        }

        return low;
    }

    private void TakeTheChunk(IndexedChunk chunk)
    {
        if (_compressed.Length < chunk.CompressedBytes)
        {
            Array.Resize(ref _compressed, chunk.CompressedBytes);
        }

        if (_chunk.Length < chunk.UncompressedBytes)
        {
            Array.Resize(ref _chunk, chunk.UncompressedBytes);
        }

        _from.Seek(_start + chunk.At, SeekOrigin.Begin);
        _at = chunk.At;
        TakeExactly(_compressed.AsSpan(0, chunk.CompressedBytes), "a chunk's compressed bytes");
        SnapshotChunkBytes.ReadInto(
            _compressed.AsSpan(0, chunk.CompressedBytes),
            _chunk.AsSpan(0, chunk.UncompressedBytes),
            chunk.Hash,
            chunk.At - SnapshotChunks.ChunkHeaderBytes);
    }

    private void RoomForOneMoreChunk()
    {
        if (_chunks.Length == _chunkCount)
        {
            Array.Resize(ref _chunks, int.Max(16, _chunks.Length * 2));
        }

        if (_chunkHashes.Length < (_chunkCount + 1) * sizeof(ulong))
        {
            Array.Resize(ref _chunkHashes, int.Max((_chunkCount + 1) * sizeof(ulong), _chunkHashes.Length * 2));
        }
    }

    // Past a chunk's compressed bytes without reading them, held to the bytes really in the stream: a seek
    // alone would run off the end of a snapshot that is cut short and never say so.
    private void SeekPast(long began, uint compressedBytes)
    {
        if (compressedBytes > (ulong)(_end - _start - _at))
        {
            throw SnapshotChunkBytes.Refused(began, "a chunk's compressed bytes", FormattableString.Invariant(
                $"needs {compressedBytes} bytes, {_end - _start - _at} left: the snapshot is cut short"));
        }

        _from.Seek(compressedBytes, SeekOrigin.Current);
        _at += compressedBytes;
    }

    private ReadOnlySpan<byte> TakeExactly(Span<byte> into, string what)
    {
        var began = _at;
        var read = _from.ReadAtLeast(into, into.Length, throwOnEndOfStream: false);
        _at += read;
        BytesRead += read;
        if (read < into.Length)
        {
            throw SnapshotChunkBytes.Refused(began, what, FormattableString.Invariant(
                $"needs {into.Length} bytes, {read} left: the snapshot is cut short"));
        }

        return into;
    }
}
