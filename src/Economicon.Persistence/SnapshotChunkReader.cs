// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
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
    // Where the closing bytes of the compressor's stream are read into: it has no output of its own, and a
    // byte of room lets the decompressor say so rather than ask for more room.
    private readonly byte[] _nothingToWrite = new byte[1];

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
        var decoder = new BrotliDecoder();
        try
        {
            while (true)
            {
                var began = _at;
                var header = TakeExactly(_header, "a chunk's header");
                var uncompressedBytes = BinaryPrimitives.ReadUInt32LittleEndian(header);
                var compressedBytes = BinaryPrimitives.ReadUInt32LittleEndian(header[sizeof(uint)..]);
                var hash = BinaryPrimitives.ReadUInt64LittleEndian(header[(sizeof(uint) + sizeof(uint))..]);
                if (uncompressedBytes == 0)
                {
                    CloseTheStream(ref decoder, began, compressedBytes, hash);
                    break;
                }

                ReadOneChunk(ref decoder, began, uncompressedBytes, compressedBytes, hash);
                sizes.Add((int)compressedBytes);
            }
        }
        finally
        {
            decoder.Dispose();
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
            throw Refused(began, "the snapshot's version", FormattableString.Invariant(
                $"a snapshot's version is {SnapshotChunks.FormVersion}, found {version}"));
        }
    }

    // Every bound judged before the bytes it speaks of are taken: the chunk's uncompressed bytes against
    // the limit for one chunk and against what is left of the limit for the whole snapshot, and its
    // compressed bytes against the most a chunk of that size can come to.
    private void ReadOneChunk(
        ref BrotliDecoder decoder, long began, uint uncompressedBytes, uint compressedBytes, ulong hash)
    {
        if (uncompressedBytes > (uint)_maxChunkBytes)
        {
            throw Refused(began, "a chunk's uncompressed byte count", FormattableString.Invariant(
                $"a chunk holds at most {_maxChunkBytes} uncompressed bytes, and this one states {uncompressedBytes}"));
        }

        if (uncompressedBytes > (uint)(_maxUncompressedBytes - _filled))
        {
            throw Refused(began, "a chunk's uncompressed byte count", FormattableString.Invariant(
                $"a snapshot comes to at most {_maxUncompressedBytes} uncompressed bytes, and this chunk's {uncompressedBytes} would pass that with {_filled} already read"));
        }

        var bound = SnapshotChunks.CompressedBoundOf((int)uncompressedBytes);
        if (compressedBytes > (uint)bound)
        {
            throw Refused(began, "a chunk's compressed byte count", FormattableString.Invariant(
                $"{uncompressedBytes} uncompressed bytes compress to at most {bound}, and this chunk states {compressedBytes}"));
        }

        RoomForOneMoreChunk((int)uncompressedBytes, (int)compressedBytes);
        TakeExactly(_compressed.AsSpan(0, (int)compressedBytes), "a chunk's compressed bytes");
        Decompressed(ref decoder, began, (int)uncompressedBytes, (int)compressedBytes);

        var bytes = _uncompressed.AsSpan(_filled, (int)uncompressedBytes);
        if (StateHash.Of(bytes) != hash)
        {
            throw Refused(began, "a chunk's bytes", "they do not hash to the number the chunk carries, so this chunk is damaged");
        }

        BinaryPrimitives.WriteUInt64LittleEndian(_chunkHashes.AsSpan(_chunkCount * sizeof(ulong)), hash);
        _chunkCount++;
        _filled += (int)uncompressedBytes;
    }

    // The chunk's compressed bytes into room for exactly the bytes it states, so a chunk that really holds
    // more is refused by the decompressor running out of room rather than by taking that memory.
    private void Decompressed(ref BrotliDecoder decoder, long began, int uncompressedBytes, int compressedBytes)
    {
        var status = decoder.Decompress(
            _compressed.AsSpan(0, compressedBytes),
            _uncompressed.AsSpan(_filled, uncompressedBytes),
            out var taken,
            out var written);
        if (status == OperationStatus.InvalidData)
        {
            throw Refused(began, "a chunk's compressed bytes", "they are not what a snapshot's compressor writes");
        }

        if (status == OperationStatus.DestinationTooSmall)
        {
            throw Refused(began, "a chunk's compressed bytes", FormattableString.Invariant(
                $"they come back as more than the {uncompressedBytes} uncompressed bytes the chunk states"));
        }

        if (written != uncompressedBytes || taken != compressedBytes)
        {
            throw Refused(began, "a chunk's compressed bytes", FormattableString.Invariant(
                $"{taken} of its {compressedBytes} bytes came back as {written} bytes, not the {uncompressedBytes} the chunk states"));
        }

        // A decompressor may take a chunk's bytes into its own buffer and hand them out later, so a full
        // destination is not on its own proof that the chunk held no more. Asked for one more byte with no
        // more input, a chunk that is what it says has none to give.
        var over = decoder.Decompress(default, _nothingToWrite, out _, out var extra);
        if (extra != 0 || over == OperationStatus.DestinationTooSmall)
        {
            throw Refused(began, "a chunk's compressed bytes", FormattableString.Invariant(
                $"they come back as more than the {uncompressedBytes} uncompressed bytes the chunk states"));
        }
    }

    // The end marker: no uncompressed bytes of its own, the bytes that close the compressor's stream, and
    // the hash of every chunk hash in order, which refuses a chunk dropped, repeated or out of order.
    private void CloseTheStream(ref BrotliDecoder decoder, long began, uint compressedBytes, ulong hash)
    {
        var bound = SnapshotChunks.CompressedBoundOf(0);
        if (compressedBytes > (uint)bound)
        {
            throw Refused(began, "the end marker's compressed byte count", FormattableString.Invariant(
                $"the bytes that close a snapshot's compressed stream come to at most {bound}, and the marker states {compressedBytes}"));
        }

        RoomForOneMoreChunk(0, (int)compressedBytes);
        TakeExactly(_compressed.AsSpan(0, (int)compressedBytes), "the end marker's compressed bytes");
        var status = decoder.Decompress(
            _compressed.AsSpan(0, (int)compressedBytes), _nothingToWrite, out var taken, out var written);
        if (status != OperationStatus.Done || written != 0 || taken != compressedBytes)
        {
            throw Refused(began, "the end marker's compressed bytes", FormattableString.Invariant(
                $"they do not close the snapshot's compressed stream: '{status}' with {written} bytes left to read back"));
        }

        var chunks = StateHash.Of(_chunkHashes.AsSpan(0, _chunkCount * sizeof(ulong)));
        if (chunks != hash)
        {
            throw Refused(began, "the end marker's hash", FormattableString.Invariant(
                $"the {_chunkCount} chunks read do not hash to the number it carries, so a chunk is missing, repeated or out of its order"));
        }
    }

    private void RefuseBytesAfterTheEnd()
    {
        if (_from.ReadByte() >= 0)
        {
            throw Refused(_at, "the end of the snapshot", "there are bytes after its end marker");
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
            throw Refused(began, what, FormattableString.Invariant(
                $"needs {into.Length} bytes, {read} left: the snapshot is cut short"));
        }

        return into;
    }

    private static ByteFormatException Refused(long began, string what, string reason) => new(
        FormattableString.Invariant($"At byte {began} of the snapshot, reading {what}: {reason}."),

        // The exception's own offset is an int: a snapshot read past that is longer than one can count, and
        // the message carries the true byte either way.
        (int)long.Min(began, int.MaxValue),
        what);
}
