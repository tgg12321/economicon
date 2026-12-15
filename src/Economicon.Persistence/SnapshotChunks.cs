// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// The form a snapshot is written and read as: a version, then chunks, then an end marker. Each chunk
/// carries a fixed number of the snapshot's uncompressed bytes, compressed on its own, so no buffer has to
/// hold a whole large store compressed (design section 6).
/// </summary>
/// <remarks>
/// <para>
/// The bytes: the version as an unsigned 32-bit number, then each chunk as its uncompressed byte count, its
/// compressed byte count, the hash of its uncompressed bytes and that many compressed bytes. A chunk of no
/// uncompressed bytes is the end marker: it carries no compressed bytes, and its hash is the hash of every
/// chunk hash before it, so a chunk dropped, repeated or put out of order is refused.
/// </para>
/// <para>
/// Each chunk gets a compressor of its own, closed with the chunk, so any one chunk reads back without the
/// chunks before it and a reader can answer a query from the chunks a store's page sits in
/// (work/m2-queries-watches/questions.md, Q26). The cost is a compressor per chunk rather than one a save,
/// which the owner took over whole-file reads on every query.
/// </para>
/// <para>
/// The uncompressed bytes open with the store directory, in front of the tick: where each store's bytes
/// start and how many there are. It comes first because the ID table behind it carries no total length, so
/// the first store's offset is the only thing that tells a reader how far the parts before the stores go
/// without parsing them. Every chunk but the last holds exactly one chunk's bytes, so an offset in the
/// directory says which chunk a store's row sits in by division alone.
/// </para>
/// </remarks>
internal static class SnapshotChunks
{
    /// <summary>The version of the chunked form, in front of the chunks and read before anything else.</summary>
    internal const uint FormVersion = 2;

    internal const int VersionBytes = sizeof(uint);

    /// <summary>A chunk's uncompressed byte count, its compressed byte count and its hash.</summary>
    internal const int ChunkHeaderBytes = sizeof(uint) + sizeof(uint) + sizeof(ulong);

    /// <summary>A store's own mark and the length of its bytes, in front of the bytes themselves.</summary>
    internal const int StoreBytesHeaderBytes = sizeof(byte) + sizeof(uint);

    /// <summary>
    /// A directory entry: where a store's bytes start in the snapshot's uncompressed bytes, as a signed
    /// 64-bit number, and how many of them there are.
    /// </summary>
    internal const int StoreDirectoryEntryBytes = sizeof(long) + sizeof(int);

    /// <summary>
    /// The smallest chunk a snapshot may be written at. Small enough that a world of a few hundred bytes is
    /// still written as several chunks, which is what a test of the chunking needs.
    /// </summary>
    internal const int SmallestChunkBytes = 64;

    /// <summary>
    /// The largest chunk a snapshot may be written at: a quarter of a gigabyte, kept well under the longest
    /// array there can be so that <see cref="CompressedBoundOf"/> cannot pass it.
    /// </summary>
    internal const int LargestChunkBytes = 1 << 28;

    /// <summary>
    /// Brotli's quality, picked by the benchmark in work/m2-snapshots/progress.md (T6): 80.1% of the
    /// snapshot's bytes in 67 ms a save of <c>autosave-load</c>'s shape, where deflate's fastest level took
    /// 227 ms for 83.1%.
    /// </summary>
    internal const int BrotliQuality = 1;

    /// <summary>Brotli's window, the largest the format has: 4 MiB of backward references.</summary>
    internal const int BrotliWindow = 22;

    // What a compressor may add to bytes it cannot compress: Brotli's stream header and a flush marker a
    // chunk, and deflate's stored-block headers, all of which came to 3 bytes on 64 KiB of random bytes in
    // the measurement. A sixty-fourth and a kilobyte is far above that and never overflows a chunk's bound.
    private const int MostBytesACompressorAdds = 1024;

    /// <summary>
    /// The most compressed bytes a chunk of <paramref name="uncompressedBytes"/> can come to, which is what
    /// a reader holds a chunk's stated compressed byte count to before it reads that many bytes.
    /// </summary>
    internal static int CompressedBoundOf(int uncompressedBytes) =>
        uncompressedBytes + (uncompressedBytes / 64) + MostBytesACompressorAdds;

    /// <summary>
    /// The bytes a directory of <paramref name="storeCount"/> stores takes: the count, then an entry each.
    /// </summary>
    internal static int StoreDirectoryBytesFor(int storeCount) =>
        sizeof(uint) + (storeCount * StoreDirectoryEntryBytes);
}
