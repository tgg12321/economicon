// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.IO.Compression;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A snapshot written as compressed chunks, for the tests of reading one back: the bytes themselves, and
/// the places in them a test changes to make bytes no writer would have produced.
/// </summary>
internal static class WrittenSnapshot
{
    /// <summary>Where the first chunk's header begins: straight after the snapshot's version.</summary>
    internal const int FirstChunkHeader = sizeof(uint);

    /// <summary>Within a chunk's header: its uncompressed byte count, then its compressed byte count.</summary>
    internal const int UncompressedByteCount = 0;
    internal const int CompressedByteCount = sizeof(uint);

    /// <summary>A chunk's header is its two counts and its hash, and then come its compressed bytes.</summary>
    internal const int ChunkHeaderBytes = sizeof(uint) + sizeof(uint) + sizeof(ulong);

    /// <summary>The version a test writes in front of chunks of its own, the one the reader takes.</summary>
    internal const uint SnapshotFormVersion = 2;

    /// <summary>The bytes <paramref name="world"/>'s snapshot is written as at that chunk size.</summary>
    internal static byte[] BytesOf(World world, int chunkSizeBytes)
    {
        var written = new MemoryStream();
        WorldSnapshot.Of(world).WriteTo(written, chunkSizeBytes);
        return written.ToArray();
    }

    /// <summary>Reads <paramref name="bytes"/> back under the limits a caller passes.</summary>
    internal static SavedWorld ReadBack(byte[] bytes, int maxChunkBytes, int maxUncompressedBytes) =>
        SavedWorld.ReadFrom(new MemoryStream(bytes, writable: false), maxChunkBytes, maxUncompressedBytes);

    /// <summary>
    /// Where chunk <paramref name="index"/>'s compressed bytes begin in <paramref name="bytes"/> and how
    /// many uncompressed and compressed bytes it carries, found by walking the headers from the first.
    /// </summary>
    internal static (int At, int UncompressedBytes, int CompressedBytes) ChunkAt(byte[] bytes, int index)
    {
        var at = FirstChunkHeader;
        for (var chunk = 0; ; chunk++)
        {
            var uncompressed = (int)BinaryPrimitives.ReadUInt32LittleEndian(
                bytes.AsSpan(at + UncompressedByteCount));
            var compressed = (int)BinaryPrimitives.ReadUInt32LittleEndian(
                bytes.AsSpan(at + CompressedByteCount));
            if (chunk == index)
            {
                return (at + ChunkHeaderBytes, uncompressed, compressed);
            }

            at += ChunkHeaderBytes + compressed;
        }
    }

    /// <summary>
    /// The snapshot's own uncompressed bytes: every chunk decompressed on its own and laid end to end, as
    /// the form says a reader may take them.
    /// </summary>
    internal static byte[] Uncompressed(byte[] bytes)
    {
        var uncompressed = new MemoryStream();
        for (var chunk = 0; ; chunk++)
        {
            var (at, uncompressedBytes, compressedBytes) = ChunkAt(bytes, chunk);
            if (uncompressedBytes == 0)
            {
                return uncompressed.ToArray();
            }

            var into = new byte[uncompressedBytes];
            using (var decoder = new BrotliDecoder())
            {
                decoder.Decompress(bytes.AsSpan(at, compressedBytes), into, out _, out _);
            }

            uncompressed.Write(into);
        }
    }

    /// <summary>
    /// Where each store's byte form sits in <paramref name="uncompressed"/> and how many bytes it takes, as
    /// the directory at the front of a snapshot's own bytes gives them.
    /// </summary>
    internal static (long At, int Length)[] StoreDirectoryIn(byte[] uncompressed)
    {
        var count = (int)BinaryPrimitives.ReadUInt32LittleEndian(uncompressed);
        var entries = new (long At, int Length)[count];
        for (var store = 0; store < count; store++)
        {
            var at = sizeof(uint) + (store * (sizeof(long) + sizeof(int)));
            entries[store] = (
                BinaryPrimitives.ReadInt64LittleEndian(uncompressed.AsSpan(at)),
                BinaryPrimitives.ReadInt32LittleEndian(uncompressed.AsSpan(at + sizeof(long))));
        }

        return entries;
    }

    /// <summary>
    /// <paramref name="uncompressed"/> written as the chunked form, for a test that changes a snapshot's own
    /// bytes and asks what a reader makes of them.
    /// </summary>
    internal static byte[] ChunkedFrom(byte[] uncompressed, int chunkSizeBytes)
    {
        var written = new MemoryStream();
        var version = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(version, SnapshotFormVersion);
        written.Write(version);
        var hashes = new MemoryStream();
        for (var at = 0; at < uncompressed.Length; at += chunkSizeBytes)
        {
            var chunk = uncompressed.AsSpan(at, int.Min(chunkSizeBytes, uncompressed.Length - at));
            var compressed = new byte[chunk.Length + (chunk.Length / 64) + 1024];
            BrotliEncoder.TryCompress(chunk, compressed, out var compressedBytes);
            WriteTheHeader(written, chunk.Length, compressedBytes, StateHash.Of(chunk));
            written.Write(compressed.AsSpan(0, compressedBytes));
            var hash = new byte[sizeof(ulong)];
            BinaryPrimitives.WriteUInt64LittleEndian(hash, StateHash.Of(chunk));
            hashes.Write(hash);
        }

        WriteTheHeader(written, 0, 0, StateHash.Of(hashes.ToArray()));
        return written.ToArray();
    }

    /// <summary>The same bytes with the 32-bit number at <paramref name="offset"/> set to something else.</summary>
    internal static byte[] WithTheNumberAt(byte[] bytes, int offset, uint value)
    {
        var changed = bytes.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(changed.AsSpan(offset), value);
        return changed;
    }

    private static void WriteTheHeader(Stream to, int uncompressedBytes, int compressedBytes, ulong hash)
    {
        var header = new byte[ChunkHeaderBytes];
        BinaryPrimitives.WriteUInt32LittleEndian(header, (uint)uncompressedBytes);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(CompressedByteCount), (uint)compressedBytes);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(CompressedByteCount + sizeof(uint)), hash);
        to.Write(header);
    }

    /// <summary>The same bytes with one bit of the byte at <paramref name="offset"/> flipped.</summary>
    internal static byte[] WithABitFlippedAt(byte[] bytes, int offset)
    {
        var changed = bytes.ToArray();
        changed[offset] ^= 1;
        return changed;
    }
}
