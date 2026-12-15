// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.IO.Compression;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// What every reader of a chunk does with it, whichever chunks it takes: hold the counts the chunk states
/// to the caller's limits, decompress its bytes into room for exactly as many as it states, and check them
/// against the hash it carries. The whole read and the read of one range differ only in which chunks they
/// take, so these checks are the same for both.
/// </summary>
internal static class SnapshotChunkBytes
{
    /// <summary>
    /// Holds what a chunk's header claims to the limits the caller passed, before any of its bytes are
    /// taken: its uncompressed bytes against the limit for one chunk and against what is left of the limit
    /// for the whole snapshot, and its compressed bytes against the most a chunk of that size can come to.
    /// <paramref name="began"/> is the byte of the stream the chunk's header started at, which a refusal
    /// names, and <paramref name="alreadyRead"/> how many uncompressed bytes the chunks before it came to.
    /// </summary>
    internal static void CheckTheCounts(
        long began,
        uint uncompressedBytes,
        uint compressedBytes,
        int maxChunkBytes,
        int maxUncompressedBytes,
        long alreadyRead)
    {
        if (uncompressedBytes > (uint)maxChunkBytes)
        {
            throw Refused(began, "a chunk's uncompressed byte count", FormattableString.Invariant(
                $"a chunk holds at most {maxChunkBytes} uncompressed bytes, and this one states {uncompressedBytes}"));
        }

        if (uncompressedBytes > (ulong)(maxUncompressedBytes - alreadyRead))
        {
            throw Refused(began, "a chunk's uncompressed byte count", FormattableString.Invariant(
                $"a snapshot comes to at most {maxUncompressedBytes} uncompressed bytes, and this chunk's {uncompressedBytes} would pass that with {alreadyRead} already read"));
        }

        var bound = SnapshotChunks.CompressedBoundOf((int)uncompressedBytes);
        if (compressedBytes > (uint)bound)
        {
            throw Refused(began, "a chunk's compressed byte count", FormattableString.Invariant(
                $"{uncompressedBytes} uncompressed bytes compress to at most {bound}, and this chunk states {compressedBytes}"));
        }
    }

    /// <summary>
    /// One chunk's bytes into <paramref name="into"/>, which is room for exactly as many as the chunk
    /// states, and checked against the <paramref name="hash"/> it carries. <paramref name="began"/> is the
    /// byte of the stream the chunk's header started at, which a refusal names.
    /// </summary>
    internal static void ReadInto(ReadOnlySpan<byte> compressed, Span<byte> into, ulong hash, long began)
    {
        Decompress(compressed, into, began);
        if (StateHash.Of(into) != hash)
        {
            throw Refused(
                began,
                "a chunk's bytes",
                "they do not hash to the number the chunk carries, so this chunk is damaged");
        }
    }

    internal static ByteFormatException Refused(long began, string what, string reason) => new(
        FormattableString.Invariant($"At byte {began} of the snapshot, reading {what}: {reason}."),

        // The exception's own offset is an int: a snapshot read past that is longer than one can count, and
        // the message carries the true byte either way.
        (int)long.Min(began, int.MaxValue),
        what);

    // The decompressor is the chunk's own: each chunk was compressed on its own and needs no chunk before
    // it. The destination is the bytes the chunk states, so a chunk that really holds more is refused by
    // the decompressor running out of room rather than by taking that memory.
    private static void Decompress(ReadOnlySpan<byte> compressed, Span<byte> into, long began)
    {
        var decoder = new BrotliDecoder();
        try
        {
            var status = decoder.Decompress(compressed, into, out var taken, out var written);
            if (status == OperationStatus.InvalidData)
            {
                throw Refused(
                    began, "a chunk's compressed bytes", "they are not what a snapshot's compressor writes");
            }

            if (status == OperationStatus.DestinationTooSmall)
            {
                throw Refused(began, "a chunk's compressed bytes", FormattableString.Invariant(
                    $"they come back as more than the {into.Length} uncompressed bytes the chunk states"));
            }

            if (written != into.Length || taken != compressed.Length)
            {
                throw Refused(began, "a chunk's compressed bytes", FormattableString.Invariant(
                    $"{taken} of its {compressed.Length} bytes came back as {written} bytes, not the {into.Length} the chunk states"));
            }

            RefuseAChunkWithMoreToGive(ref decoder, into.Length, began);
        }
        finally
        {
            decoder.Dispose();
        }
    }

    // A decompressor may take a chunk's bytes into its own buffer and hand them out later, so a full
    // destination is not on its own proof that the chunk held no more. Asked for one more byte with no more
    // input, a chunk that is what it says has none to give.
    private static void RefuseAChunkWithMoreToGive(ref BrotliDecoder decoder, int uncompressedBytes, long began)
    {
        Span<byte> nothingToWrite = stackalloc byte[1];
        var over = decoder.Decompress(default, nothingToWrite, out _, out var extra);
        if (extra != 0 || over == OperationStatus.DestinationTooSmall)
        {
            throw Refused(began, "a chunk's compressed bytes", FormattableString.Invariant(
                $"they come back as more than the {uncompressedBytes} uncompressed bytes the chunk states"));
        }
    }
}
