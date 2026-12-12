// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The numbers one run of <c>autosave-load</c> saves by, all of them the caller's and none of them a constant
/// of the load (work/m2-snapshots/goal.md, <c>autosave-load</c>): how many ticks there are between two
/// autosaves, how many pooled copies the saves go into, the chunk size each save is written at, and the
/// limits a save is read back under. The limits are sized from the snapshot's own bytes (progress.md, T1).
/// </summary>
/// <param name="EveryTicks">Ticks between one autosave and the next.</param>
/// <param name="PooledCopies">
/// The copies of the world the writer keeps and reuses: a save asked for while every one of them is still
/// being written is refused (questions.md, A4).
/// </param>
/// <param name="ChunkSizeBytes">The uncompressed bytes of the snapshot one chunk of a save holds.</param>
/// <param name="MaxChunkBytes">The most a chunk of a save read back may decompress to.</param>
/// <param name="MaxUncompressedBytes">The most a whole save read back may decompress to.</param>
public sealed record AutosaveSaving(
    int EveryTicks, int PooledCopies, int ChunkSizeBytes, int MaxChunkBytes, int MaxUncompressedBytes);
