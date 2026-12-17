// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Jobs;

/// <summary>
/// Work a <see cref="JobScheduler"/> runs one chunk at a time, on several threads at once. The caller makes
/// the job once and reuses it every tick: the work is an object with fields, so handing it over allocates
/// nothing (work/m1-jobs/progress.md, T1).
/// </summary>
public abstract class ChunkJob
{
    // A job's fields belong to one call until all its chunks have ended, even across schedulers.
    private int _running;

    /// <summary>
    /// Does the work of one chunk. Several threads call it at the same time, each with a chunk of its own, so
    /// it may write only what belongs to its chunk's elements or to its <see cref="Chunk.Index"/>.
    /// </summary>
    public abstract void RunChunk(in Chunk chunk);

    internal void BeginCall()
    {
        if (Interlocked.Exchange(ref _running, 1) != 0)
        {
            throw new InvalidOperationException(
                "This job is already running. One job object cannot run for two callers at once: "
                + "give each world a job of its own.");
        }
    }

    internal void EndCall() => Volatile.Write(ref _running, 0);
}
