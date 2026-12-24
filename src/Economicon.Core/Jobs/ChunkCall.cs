// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.ExceptionServices;

namespace Economicon.Core.Jobs;

/// <summary>
/// One caller's parallel call while it runs: the job, the chunks no thread has taken yet, the chunks that
/// have not ended, and what a chunk threw. A <see cref="JobScheduler"/> keeps one for each caller that is
/// inside it at the same moment and uses them again call after call, so a call allocates nothing.
/// </summary>
internal sealed class ChunkCall
{
    // Where the caller sleeps until its last chunks, taken by workers, have ended.
    private readonly object _doneGate = new();
    private readonly Lock _failureGate = new();

    // The thread whose call this is, or null while no caller holds it.
    private Thread? _caller;

    // Written by the caller before it publishes _unclaimed and read by a thread only after that thread has
    // claimed a chunk: until the chunk ends the call cannot, so what it reads is that call's.
    private ChunkJob? _job;
    private int _count;
    private int _chunkSize;
    private int _chunkCount;

    // Chunks no thread has taken yet, and chunks that have not run to their end.
    private int _unclaimed;
    private int _unfinished;

    // The exception of the lowest-numbered chunk that has thrown.
    private Exception? _failure;
    private int _failedChunk;

    public bool HasAChunkToTake => Volatile.Read(ref _unclaimed) > 0;

    public bool IsMadeBy(Thread thread) => ReferenceEquals(Volatile.Read(ref _caller), thread);

    /// <summary>Takes this call for <paramref name="caller"/> if no caller holds it.</summary>
    public bool TryReserveFor(Thread caller) => Interlocked.CompareExchange(ref _caller, caller, null) is null;

    /// <summary>Makes the job's chunks available to every thread that looks.</summary>
    public void Start(ChunkJob job, int count, int chunkSize)
    {
        _job = job;
        _count = count;
        _chunkSize = chunkSize;
        _chunkCount = JobScheduler.ChunkCount(count, chunkSize);
        _unfinished = _chunkCount;
        Interlocked.Exchange(ref _unclaimed, _chunkCount);
    }

    /// <summary>Takes the next chunk and runs it on the current thread; false when every chunk is taken.</summary>
    public bool TryRunAChunk(int threadNumber)
    {
        if (!TryClaimChunk(out var index))
        {
            return false;
        }

        var start = index * _chunkSize;

        // Not start + size compared with the count: near the largest count that sum does not fit an int.
        var end = _count - start < _chunkSize ? _count : start + _chunkSize;
        try
        {
            _job!.RunChunk(new Chunk(index, start, end, threadNumber));
        }
        catch (Exception failure)
        {
            // Not swallowed: carried to the thread that made the call, which throws it. Left alone it
            // would end the process from a worker, and skip the count below from any thread.
            KeepTheLowestChunksFailure(index, failure, threadNumber);
        }

        if (Interlocked.Decrement(ref _unfinished) == 0)
        {
            // The caller may have seen the count and gone already, and another caller may hold this call by
            // now: it wakes for nothing, looks at its own count and waits again.
            lock (_doneGate)
            {
                Monitor.PulseAll(_doneGate);
            }
        }

        return true;
    }

    /// <summary>
    /// Waits for the chunks other threads took, gives the call back for the next caller, and throws what the
    /// lowest-numbered failing chunk threw.
    /// </summary>
    public void Finish()
    {
        WaitForTheLastChunks();
        var failure = _failure;
        _failure = null;
        _job = null;
        Volatile.Write(ref _caller, null);

        if (failure is not null)
        {
            // As the chunk threw it, with the chunk's own stack trace.
            ExceptionDispatchInfo.Throw(failure);
        }
    }

    // Chunks are taken in index order, one compare-and-swap each. A thread that wins the swap holds a chunk
    // of the call that is running here at that moment, whichever call it saw when it first looked.
    private bool TryClaimChunk(out int index)
    {
        var unclaimed = Volatile.Read(ref _unclaimed);
        while (unclaimed > 0)
        {
            var found = Interlocked.CompareExchange(ref _unclaimed, unclaimed - 1, unclaimed);
            if (found == unclaimed)
            {
                index = _chunkCount - unclaimed;
                return true;
            }

            unclaimed = found;
        }

        index = 0;
        return false;
    }

    private void KeepTheLowestChunksFailure(int index, Exception failure, int threadNumber)
    {
        lock (_failureGate)
        {
            if (_failure is null || index < _failedChunk)
            {
                _failure = failure;
                _failedChunk = index;

                // The thread goes with the failure: thrown again on the caller's thread it says nothing
                // about where it was raised, and a crash report names that thread
                // (JobScheduler.ThreadOfTheFailingChunk). Under the gate, because a job may throw one
                // exception object from several chunks at once and an exception's own data is not made for
                // two threads. An exception whose type refuses to hold it is left alone: the failure itself
                // matters more than where it came from.
                if (!failure.Data.IsReadOnly)
                {
                    failure.Data[JobScheduler.FailingThreadKey] = threadNumber;
                }
            }
        }
    }

    private void WaitForTheLastChunks()
    {
        for (var round = 0; round < JobScheduler.SpinRounds; round++)
        {
            if (Volatile.Read(ref _unfinished) == 0)
            {
                return;
            }

            Thread.SpinWait(JobScheduler.SpinsPerRound);
        }

        lock (_doneGate)
        {
            while (Volatile.Read(ref _unfinished) != 0)
            {
                Monitor.Wait(_doneGate);
            }
        }
    }
}
