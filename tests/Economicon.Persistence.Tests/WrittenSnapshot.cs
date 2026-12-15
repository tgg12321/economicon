// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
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

    /// <summary>The same bytes with the 32-bit number at <paramref name="offset"/> set to something else.</summary>
    internal static byte[] WithTheNumberAt(byte[] bytes, int offset, uint value)
    {
        var changed = bytes.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(changed.AsSpan(offset), value);
        return changed;
    }

    /// <summary>The same bytes with one bit of the byte at <paramref name="offset"/> flipped.</summary>
    internal static byte[] WithABitFlippedAt(byte[] bytes, int offset)
    {
        var changed = bytes.ToArray();
        changed[offset] ^= 1;
        return changed;
    }
}
