// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Jobs;

/// <summary>
/// Work a <see cref="JobScheduler"/> runs one chunk at a time, on several threads at once. The caller makes
/// the job once and reuses it every tick: the work is an object with fields, so handing it over allocates
/// nothing (work/m1-jobs/progress.md, T1).
/// </summary>
public abstract class ChunkJob
{
    /// <summary>
    /// Does the work of one chunk. Several threads call it at the same time, each with a chunk of its own, so
    /// it may write only what belongs to its chunk's elements or to its <see cref="Chunk.Index"/>.
    /// </summary>
    public abstract void RunChunk(in Chunk chunk);
}
