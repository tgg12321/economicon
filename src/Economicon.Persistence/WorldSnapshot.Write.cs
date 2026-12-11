// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// Writing a snapshot out as compressed chunks, which is the layer above the copy in memory
/// (work/m2-snapshots/questions.md, A1).
/// </summary>
public sealed partial class WorldSnapshot
{
    // The writer of the last chunk size this snapshot was written at, kept so a save after the first
    // allocates neither its chunk buffer nor its compressed buffer: an autosave every so many ticks writes
    // at one chunk size for the life of the world.
    private SnapshotChunkWriter? _chunks;

    // The progress of a save of this snapshot nobody reads: a SnapshotWriter hands in its own, which its
    // host reads while the save is written.
    private SaveProgressCounter? _progressNobodyReads;

    /// <summary>
    /// Writes the snapshot to <paramref name="to"/> as compressed chunks of
    /// <paramref name="chunkSizeBytes"/> uncompressed bytes each, which
    /// <see cref="SavedWorld.ReadFrom"/> reads back. The chunk size is the caller's: no buffer here holds
    /// more than one chunk, compressed or not, however large a store is. One call at a time: the buffers
    /// it keeps between saves are its own.
    /// </summary>
    /// <param name="to">Where the bytes go. Nothing seeks in it; it is written through once.</param>
    /// <param name="chunkSizeBytes">How many of the snapshot's bytes each chunk carries.</param>
    /// <exception cref="ArgumentNullException"><paramref name="to"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="chunkSizeBytes"/> is under 64 bytes or over 256 MiB.
    /// </exception>
    public void WriteTo(Stream to, int chunkSizeBytes) =>
        WriteTo(to, chunkSizeBytes, _progressNobodyReads ??= new SaveProgressCounter());

    /// <summary>
    /// Takes the buffers a save at <paramref name="chunkSizeBytes"/> needs now, by writing this snapshot to
    /// nowhere once, so the first save of it allocates no more on the thread it is written on than a later
    /// one: what <see cref="SnapshotWriter"/> calls for every copy it pools, where otherwise each copy's
    /// first save would report its own buffers instead of what a save costs. A write and not the buffers one
    /// by one, because the sizes they settle at are this world's and only a write finds them all.
    /// </summary>
    internal void PrepareToWriteAt(int chunkSizeBytes) => WriteTo(Stream.Null, chunkSizeBytes);

    /// <summary>
    /// The same write, counting into <paramref name="progress"/> as it goes: what
    /// <see cref="SnapshotWriter"/> calls on the host's thread so the host can read how far the save has got.
    /// </summary>
    internal void WriteTo(Stream to, int chunkSizeBytes, SaveProgressCounter progress)
    {
        ArgumentNullException.ThrowIfNull(to);
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSizeBytes, SnapshotChunks.SmallestChunkBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(chunkSizeBytes, SnapshotChunks.LargestChunkBytes);

        if (_chunks is null || _chunks.ChunkBytes != chunkSizeBytes)
        {
            _chunks = new SnapshotChunkWriter(chunkSizeBytes);
        }

        _chunks.Write(to, this, progress);
    }
}
