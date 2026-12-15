// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// Reads the chunks a <see cref="SnapshotChunkWriter"/> wrote back into the snapshot's uncompressed bytes.
/// The bytes come from a save, a replay or another player, so every count is held to the limits the caller
/// passes and to the bytes really there before any memory is taken by it (design section 8).
/// </summary>
internal sealed class SnapshotChunkReader
{
    private readonly Stream _from;
    private readonly int _maxChunkBytes;
    private readonly int _maxUncompressedBytes;
    private readonly byte[] _header = new byte[SnapshotChunks.ChunkHeaderBytes];

    private byte[] _uncompressed = [];
    private byte[] _compressed = [];
    private byte[] _chunkHashes = [];
    private int _filled;
    private int _chunkCount;

    // Where the next byte comes from, counted from the stream's start, so a refusal says where. A long
    // because a stream may hold more bytes than an int counts, however little of it is ever read.
    private long _at;

    internal SnapshotChunkReader(Stream from, int maxChunkBytes, int maxUncompressedBytes)
    {
        _from = from;
        _maxChunkBytes = maxChunkBytes;
        _maxUncompressedBytes = maxUncompressedBytes;
    }

    /// <summary>
    /// The buffer the snapshot's uncompressed bytes were read into, which the saved world read out of them
    /// keeps rather than copying: its first <see cref="ByteCount"/> bytes are the snapshot's.
    /// </summary>
    internal byte[] Bytes => _uncompressed;

    /// <summary>How many of <see cref="Bytes"/> the snapshot came to.</summary>
    internal int ByteCount => _filled;

    /// <summary>How many compressed bytes each chunk held, in chunk order.</summary>
    internal int[] ChunkByteCounts { get; private set; } = [];

    /// <summary>Reads the version, every chunk in order, and the end marker.</summary>
    /// <exception cref="ByteFormatException">The bytes are not a snapshot of this form.</exception>
    internal void Read()
    {
        RefuseAVersionThatIsNotOurs();
        var sizes = new List<int>();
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

            ReadOneChunk(began, uncompressedBytes, compressedBytes, hash);
            sizes.Add((int)compressedBytes);
        }

        RefuseBytesAfterTheEnd();
        ChunkByteCounts = [.. sizes];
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

    // Every bound judged before the bytes it speaks of are taken, and the chunk's bytes kept end to end in
    // one buffer, which is what makes this the whole snapshot's read rather than one range of it.
    private void ReadOneChunk(long began, uint uncompressedBytes, uint compressedBytes, ulong hash)
    {
        SnapshotChunkBytes.CheckTheCounts(
            began, uncompressedBytes, compressedBytes, _maxChunkBytes, _maxUncompressedBytes, _filled);
        RoomForOneMoreChunk((int)uncompressedBytes, (int)compressedBytes);
        TakeExactly(_compressed.AsSpan(0, (int)compressedBytes), "a chunk's compressed bytes");
        SnapshotChunkBytes.ReadInto(
            _compressed.AsSpan(0, (int)compressedBytes),
            _uncompressed.AsSpan(_filled, (int)uncompressedBytes),
            hash,
            began);
        BinaryPrimitives.WriteUInt64LittleEndian(_chunkHashes.AsSpan(_chunkCount * sizeof(ulong)), hash);
        _chunkCount++;
        _filled += (int)uncompressedBytes;
    }

    // The end marker: no uncompressed bytes and no compressed bytes, since each chunk closed its own
    // compressor and there is no stream left to close, and the hash of every chunk hash in order, which
    // refuses a chunk dropped, repeated or out of order.
    private void CheckTheEndMarker(long began, uint compressedBytes, ulong hash)
    {
        if (compressedBytes != 0)
        {
            throw SnapshotChunkBytes.Refused(began, "the end marker's compressed byte count", FormattableString.Invariant(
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
        if (_from.ReadByte() >= 0)
        {
            throw SnapshotChunkBytes.Refused(_at, "the end of the snapshot", "there are bytes after its end marker");
        }
    }

    private void RoomForOneMoreChunk(int uncompressedBytes, int compressedBytes)
    {
        // Doubling, never past the limit the caller set, which the chunk's own bytes are already under.
        if (_uncompressed.Length - _filled < uncompressedBytes)
        {
            Array.Resize(
                ref _uncompressed,
                int.Min(_maxUncompressedBytes, int.Max(_filled + uncompressedBytes, _uncompressed.Length * 2)));
        }

        if (_compressed.Length < compressedBytes)
        {
            Array.Resize(ref _compressed, compressedBytes);
        }

        if (_chunkHashes.Length < (_chunkCount + 1) * sizeof(ulong))
        {
            Array.Resize(ref _chunkHashes, int.Max((_chunkCount + 1) * sizeof(ulong), _chunkHashes.Length * 2));
        }
    }

    private ReadOnlySpan<byte> TakeExactly(Span<byte> into, string what)
    {
        var began = _at;
        var read = _from.ReadAtLeast(into, into.Length, throwOnEndOfStream: false);
        _at += read;
        if (read < into.Length)
        {
            throw SnapshotChunkBytes.Refused(began, what, FormattableString.Invariant(
                $"needs {into.Length} bytes, {read} left: the snapshot is cut short"));
        }

        return into;
    }
}
