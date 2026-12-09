// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.ExceptionServices;

namespace Economicon.Core.Jobs;

/// <summary>
/// Runs a job's chunks on a fixed set of threads (design section 4.5). Every thread is made when the
/// scheduler is, and none after. The thread count counts the threads that run chunks, the calling thread
/// among them: a scheduler of 8 threads has 7 workers, and one of 1 thread has none and runs every chunk on
/// the thread that calls it (work/m1-jobs/progress.md, T1).
/// </summary>
/// <remarks>
/// The host hands the thread count in; nothing here reads how many cores the machine has, and nothing a job
/// computes may depend on the count, because where the chunks fall does not.
/// </remarks>
public sealed class JobScheduler : IDisposable
{
    // A thread with nothing to do looks again this many times before it blocks, which is 7 to 20 us: up to
    // 30 % faster than blocking at once when calls follow each other, and nothing spent while the pool is
    // idle. Counted in rounds and not in time, because nothing here reads a clock (progress.md, T1).
    private const int SpinRounds = 64;
    private const int SpinsPerRound = 8;

    private readonly Thread[] _workers;

    // One call at a time: a second caller waits here for the first to finish.
    private readonly Lock _callGate = new();

    // Where workers sleep when there is no chunk to take, and where the caller sleeps until its last chunks,
    // taken by workers, have ended.
    private readonly object _workGate = new();
    private readonly object _doneGate = new();

    // The call being run. Written by the caller before it publishes _unclaimed and read by a thread only
    // after that thread has claimed a chunk: until the chunk ends the call cannot, so what it reads is that
    // call's.
    private ChunkJob? _job;
    private int _count;
    private int _chunkSize;
    private int _chunkCount;

    // Chunks no thread has taken yet, and chunks that have not run to their end.
    private int _unclaimed;
    private int _unfinished;

    // The exception of the lowest-numbered chunk that has thrown in the call being run.
    private readonly Lock _failureGate = new();
    private Exception? _failure;
    private int _failedChunk;

    private int _sleepers;
    private volatile bool _disposed;

    /// <summary>
    /// A scheduler whose chunks run on <paramref name="threadCount"/> threads: the thread that calls
    /// <see cref="Run"/> and <paramref name="threadCount"/> − 1 workers, started here.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="threadCount"/> is below one.</exception>
    public JobScheduler(int threadCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(threadCount, 1);
        _workers = new Thread[threadCount - 1];
        for (var worker = 0; worker < _workers.Length; worker++)
        {
            var threadNumber = worker + 1;
            _workers[worker] = new Thread(() => WorkUntilDisposed(threadNumber))
            {
                // A host that forgets to dispose the scheduler must still be able to exit.
                IsBackground = true,
                Name = FormattableString.Invariant($"Economicon job worker {threadNumber}"),
            };
            _workers[worker].Start();
        }
    }

    /// <summary>
    /// Runs <paramref name="job"/> over <paramref name="count"/> elements cut into chunks of
    /// <paramref name="chunkSize"/>, the last one holding the remainder, and returns when every chunk has
    /// run. Which thread runs which chunk, and in what order, is not fixed; where the chunks fall is.
    /// </summary>
    /// <remarks>
    /// An exception a chunk throws is thrown here once every chunk has ended, whichever thread the chunk ran
    /// on. When several chunks throw it is the lowest-numbered one's, so the caller sees the same failure
    /// with any number of threads.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The scheduler has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    /// The call was made from inside a chunk this scheduler is running.
    /// </exception>
    public void Run(ChunkJob job, int count, int chunkSize)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSize, 1);
        RefuseACallFromInsideAChunk();
        lock (_callGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (count == 0)
            {
                return;
            }

            _job = job;
            _count = count;
            _chunkSize = chunkSize;
            _chunkCount = ChunkCount(count, chunkSize);
            _unfinished = _chunkCount;
            Interlocked.Exchange(ref _unclaimed, _chunkCount);
            WakeSleepingWorkers();
            RunChunks(threadNumber: 0);
            WaitForTheLastChunks();
            _job = null;
            ThrowWhatAChunkThrew();
        }
    }

    /// <summary>
    /// Runs <paramref name="reduction"/> over the same chunks <see cref="Run"/> cuts, and returns
    /// <paramref name="initial"/> with every chunk's partial combined into it in chunk order, on the calling
    /// thread: the same value with any number of threads.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The scheduler has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    /// The call was made from inside a chunk this scheduler is running, or the reduction is already running.
    /// </exception>
    public TPartial Reduce<TPartial>(ChunkReduction<TPartial> reduction, int count, int chunkSize, TPartial initial)
    {
        ArgumentNullException.ThrowIfNull(reduction);
        return reduction.Run(this, count, chunkSize, initial);
    }

    /// <summary>Stops every worker and waits for it to end.</summary>
    public void Dispose()
    {
        lock (_callGate)
        {
            if (_disposed)
            {
                return;
            }

            // Under the workers' gate, so a worker that has just found no work cannot fall asleep past it.
            lock (_workGate)
            {
                _disposed = true;
                Monitor.PulseAll(_workGate);
            }
        }

        foreach (var worker in _workers)
        {
            worker.Join();
        }
    }

    // Written so that no step can pass what an int holds, whatever the count.
    internal static int ChunkCount(int count, int chunkSize) => count == 0 ? 0 : ((count - 1) / chunkSize) + 1;

    // A worker runs nothing but chunks, and the thread that holds the call gate is running its own call's
    // chunks. A nested call would wait for threads that are waiting for the chunk it was made from.
    private void RefuseACallFromInsideAChunk()
    {
        if (_callGate.IsHeldByCurrentThread || Array.IndexOf(_workers, Thread.CurrentThread) >= 0)
        {
            throw new InvalidOperationException(
                "A parallel call was made from inside a chunk of the same scheduler. A chunk is already one "
                + "piece of a parallel call and cannot start another: do the work in the chunk itself, or "
                + "make one call over all the elements.");
        }
    }

    private void WorkUntilDisposed(int threadNumber)
    {
        while (WaitForWork())
        {
            RunChunks(threadNumber);
        }
    }

    // False once the scheduler is disposed.
    private bool WaitForWork()
    {
        for (var round = 0; round < SpinRounds; round++)
        {
            if (Volatile.Read(ref _unclaimed) > 0)
            {
                return true;
            }

            if (_disposed)
            {
                return false;
            }

            Thread.SpinWait(SpinsPerRound);
        }

        lock (_workGate)
        {
            // Counted before the last look at _unclaimed, and the caller publishes _unclaimed before it
            // reads the count (both with a full barrier), so one of the two always sees the other: either
            // this thread sees the work or the caller sees a sleeper to wake.
            Interlocked.Increment(ref _sleepers);
            while (Volatile.Read(ref _unclaimed) == 0 && !_disposed)
            {
                Monitor.Wait(_workGate);
            }

            Interlocked.Decrement(ref _sleepers);
        }

        return !_disposed;
    }

    private void WakeSleepingWorkers()
    {
        if (Volatile.Read(ref _sleepers) > 0)
        {
            lock (_workGate)
            {
                Monitor.PulseAll(_workGate);
            }
        }
    }

    private void RunChunks(int threadNumber)
    {
        while (TryClaimChunk(out var index))
        {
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
                KeepTheLowestChunksFailure(index, failure);
            }

            if (Interlocked.Decrement(ref _unfinished) == 0)
            {
                lock (_doneGate)
                {
                    Monitor.PulseAll(_doneGate);
                }
            }
        }
    }

    // Chunks are taken in index order, one compare-and-swap each. A thread that wins the swap holds a chunk
    // of the call running at that moment, whichever call it saw when it first looked.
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

    private void KeepTheLowestChunksFailure(int index, Exception failure)
    {
        lock (_failureGate)
        {
            if (_failure is null || index < _failedChunk)
            {
                _failure = failure;
                _failedChunk = index;
            }
        }
    }

    private void ThrowWhatAChunkThrew()
    {
        var failure = _failure;
        if (failure is not null)
        {
            _failure = null;

            // As the chunk threw it, with the chunk's own stack trace.
            ExceptionDispatchInfo.Throw(failure);
        }
    }

    private void WaitForTheLastChunks()
    {
        for (var round = 0; round < SpinRounds; round++)
        {
            if (Volatile.Read(ref _unfinished) == 0)
            {
                return;
            }

            Thread.SpinWait(SpinsPerRound);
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
