// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Jobs;

/// <summary>
/// An ordered reduction a <see cref="JobScheduler"/> runs (design section 4.5): each chunk computes a partial
/// result on whichever thread runs it, and the partials are combined in chunk order on the thread that made
/// the call. The result is the one a single thread gets by folding the same chunks first to last, so the
/// combine does not have to be associative or commutative. The caller makes the reduction once and reuses it
/// every tick.
/// </summary>
/// <typeparam name="TPartial">What a chunk computes, and what the partials combine into.</typeparam>
public abstract class ChunkReduction<TPartial>
{
    private readonly PartialsJob _job;

    // One slot per chunk, written by the thread that runs the chunk and read by the fold. It grows when a
    // call brings more chunks than any before it, so not after warm-up (work/m1-jobs/progress.md, T1).
    private TPartial[] _partials = [];

    // 1 from a call's first step to its last, so a second call on the same object is refused.
    private int _running;

    protected ChunkReduction() => _job = new PartialsJob(this);

    /// <summary>
    /// Computes one chunk's partial. Several threads call it at the same time, each with a chunk of its own.
    /// </summary>
    protected abstract TPartial ReduceChunk(in Chunk chunk);

    /// <summary>
    /// Folds the next chunk's partial into what the chunks before it combined to. Called on the calling
    /// thread only, once per chunk, in chunk order.
    /// </summary>
    protected abstract TPartial Combine(TPartial combined, TPartial chunkPartial);

    internal TPartial Run(JobScheduler scheduler, int count, int chunkSize, TPartial initial)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSize, 1);
        if (Interlocked.Exchange(ref _running, 1) != 0)
        {
            throw new InvalidOperationException(
                "This reduction is already running. It keeps its chunks' partial results until they are "
                + "combined, so one object serves one call at a time: give each caller a reduction of its own.");
        }

        try
        {
            var chunkCount = JobScheduler.ChunkCount(count, chunkSize);
            if (_partials.Length < chunkCount)
            {
                _partials = new TPartial[chunkCount];
            }

            scheduler.Run(_job, count, chunkSize);
            return CombineInChunkOrder(chunkCount, initial);
        }
        finally
        {
            Volatile.Write(ref _running, 0);
        }
    }

    // The order is the chunk index and nothing else: not which thread ran a chunk, nor which finished first.
    private TPartial CombineInChunkOrder(int chunkCount, TPartial initial)
    {
        var combined = initial;
        for (var chunk = 0; chunk < chunkCount; chunk++)
        {
            combined = Combine(combined, _partials[chunk]);
        }

        return combined;
    }

    private sealed class PartialsJob(ChunkReduction<TPartial> reduction) : ChunkJob
    {
        public override void RunChunk(in Chunk chunk) => reduction._partials[chunk.Index] = reduction.ReduceChunk(chunk);
    }
}
