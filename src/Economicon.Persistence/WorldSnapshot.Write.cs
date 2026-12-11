// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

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

    /// <summary>
    /// Writes the snapshot to <paramref name="to"/> as compressed chunks of
    /// <paramref name="chunkSizeBytes"/> uncompressed bytes each, which
    /// <see cref="SavedWorld.ReadFrom"/> reads back. The chunk size is the caller's: no buffer here holds
    /// more than one chunk, compressed or not, however large a store is.
    /// </summary>
    /// <param name="to">Where the bytes go. Nothing seeks in it; it is written through once.</param>
    /// <param name="chunkSizeBytes">How many of the snapshot's bytes each chunk carries.</param>
    /// <exception cref="ArgumentNullException"><paramref name="to"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="chunkSizeBytes"/> is under 64 bytes or over 256 MiB.
    /// </exception>
    /// <exception cref="ByteFormatException">
    /// A part of the snapshot is longer than the form holds: an ID table of more than 64 KiB.
    /// </exception>
    public void WriteTo(Stream to, int chunkSizeBytes)
    {
        ArgumentNullException.ThrowIfNull(to);
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSizeBytes, SnapshotChunks.SmallestChunkBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(chunkSizeBytes, SnapshotChunks.LargestChunkBytes);

        if (_chunks is null || _chunks.ChunkBytes != chunkSizeBytes)
        {
            _chunks = new SnapshotChunkWriter(chunkSizeBytes);
        }

        _chunks.Write(to, this);
    }
}
