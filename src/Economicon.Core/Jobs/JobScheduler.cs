// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Jobs;

/// <summary>
/// Runs a job's chunks on a fixed set of threads (design section 4.5). Every thread is made when the
/// scheduler is, and none after. The thread count counts the threads that run chunks, the calling thread
/// among them: a scheduler of 8 threads has 7 workers, and one of 1 thread has none and runs every chunk on
/// the thread that calls it (work/m1-jobs/progress.md, T1).
/// </summary>
/// <remarks>
/// <para>
/// The host hands the thread count in; nothing here reads how many cores the machine has, and nothing a job
/// computes may depend on the count, because where the chunks fall does not.
/// </para>
/// <para>
/// Several threads may call one scheduler at the same time, as worlds sharing a pool do. A caller never
/// waits for another caller's call: its own thread runs its own call's chunks, and the workers take chunks
/// from the calls in progress in turn, one chunk at a time (progress.md, T3).
/// </para>
/// </remarks>
public sealed class JobScheduler : IDisposable
{
    // A thread with nothing to do looks again this many times before it blocks, which is 7 to 20 us: up to
    // 30 % faster than blocking at once when calls follow each other, and nothing spent while the pool is
    // idle. Counted in rounds and not in time, because nothing here reads a clock (progress.md, T1).
    internal const int SpinRounds = 64;
    internal const int SpinsPerRound = 8;

    /// <summary>Where a failing chunk's thread is kept on the exception (<see cref="ThreadOfTheFailingChunk"/>).</summary>
    internal const string FailingThreadKey = "Economicon.Jobs.FailingThread";

    private readonly Thread[] _workers;

    // One call for each caller that is inside Run at this moment. A caller takes a call nobody holds and
    // gives it back at the end; one is added when more callers are inside at once than ever before, so not
    // after warm-up. Workers read the array without a lock, and a call once in it stays.
    private readonly Lock _callsGate = new();
    private volatile ChunkCall[] _calls = [];

    // Where workers sleep when no call has a chunk to take.
    private readonly object _workGate = new();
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
    /// How many threads chunks of this scheduler run on, the calling thread counted: the number a profiler
    /// of its chunks' zones must be made for (<see cref="Profiler.ThreadCount"/>).
    /// </summary>
    public int ThreadCount => _workers.Length + 1;

    /// <summary>
    /// Which of a scheduler's threads ran the chunk whose failure <paramref name="failure"/> is: 0 for the
    /// thread that made the call and a worker's number otherwise; nothing for an exception no chunk threw.
    /// A chunk's failure is thrown again on the thread that made the call (<see cref="Run"/>), so this is
    /// all that is left of where it was raised, which a crash report names.
    /// </summary>
    public static int? ThreadOfTheFailingChunk(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return failure.Data[FailingThreadKey] as int?;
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
    /// The call was made from inside a chunk this scheduler is running, or the job is already running.
    /// </exception>
    public void Run(ChunkJob job, int count, int chunkSize)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSize, 1);
        RefuseACallFromInsideAChunk();
        ObjectDisposedException.ThrowIf(_disposed, this);
        job.BeginCall();
        try
        {
            if (count == 0)
            {
                return;
            }

            var call = TakeACall();
            call.Start(job, count, chunkSize);
            WakeSleepingWorkers();
            while (call.TryRunAChunk(threadNumber: 0))
            {
                // The calling thread takes its own call's chunks until none is left to take.
            }

            call.Finish();
        }
        finally
        {
            job.EndCall();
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
    /// <remarks>
    /// A call another thread is still making is finished first: by the workers while it has chunks to take,
    /// and by its own thread in any case.
    /// </remarks>
    public void Dispose()
    {
        // Under the workers' gate, so a worker that has just found no work cannot fall asleep past it.
        lock (_workGate)
        {
            _disposed = true;
            Monitor.PulseAll(_workGate);
        }

        foreach (var worker in _workers)
        {
            worker.Join();
        }
    }

    // Written so that no step can pass what an int holds, whatever the count.
    internal static int ChunkCount(int count, int chunkSize) => count == 0 ? 0 : ((count - 1) / chunkSize) + 1;

    /// <summary>
    /// Whether the calling thread is running a chunk of this scheduler: a worker runs nothing but chunks, and
    /// a thread that holds a call is running that call's chunks until the call returns. Known from what the
    /// scheduler already holds, so no thread carries a flag of its own (progress.md, T2).
    /// </summary>
    internal bool RunsAChunkOnThisThread()
    {
        var thread = Thread.CurrentThread;
        return Array.IndexOf(_workers, thread) >= 0 || IsInsideACall(thread);
    }

    /// <summary>
    /// Whether the calling thread holds a call of this scheduler, and is therefore running that call's
    /// chunks until it returns. The half of <see cref="RunsAChunkOnThisThread"/> that does not look through
    /// the workers, for a caller that has already ruled a worker out and asks often enough to mind the look
    /// (work/m2-commands-events/progress.md, T5).
    /// </summary>
    internal bool HoldsACallOnThisThread() => IsInsideACall(Thread.CurrentThread);

    // A nested call would wait for threads that are waiting for the chunk it was made from.
    private void RefuseACallFromInsideAChunk()
    {
        if (RunsAChunkOnThisThread())
        {
            throw new InvalidOperationException(
                "A parallel call was made from inside a chunk of the same scheduler. A chunk is already one "
                + "piece of a parallel call and cannot start another: do the work in the chunk itself, or "
                + "make one call over all the elements.");
        }
    }

    private bool IsInsideACall(Thread thread)
    {
        foreach (var call in _calls)
        {
            if (call.IsMadeBy(thread))
            {
                return true;
            }
        }

        return false;
    }

    private ChunkCall TakeACall()
    {
        var caller = Thread.CurrentThread;
        foreach (var call in _calls)
        {
            if (call.TryReserveFor(caller))
            {
                return call;
            }
        }

        lock (_callsGate)
        {
            var added = new ChunkCall();
            added.TryReserveFor(caller);
            _calls = [.. _calls, added];
            return added;
        }
    }

    private void WorkUntilDisposed(int threadNumber)
    {
        // Where this worker looks first for its next chunk: past the call it took the last one from, so the
        // calls in progress take turns for the workers and none is left to its caller alone.
        var nextCall = 0;
        while (WaitForWork())
        {
            while (TryRunAChunkOfTheNextCall(ref nextCall, threadNumber))
            {
                // Until no call has a chunk to take.
            }
        }
    }

    private bool TryRunAChunkOfTheNextCall(ref int nextCall, int threadNumber)
    {
        var calls = _calls;
        for (var tried = 0; tried < calls.Length; tried++)
        {
            var call = (nextCall + tried) % calls.Length;
            if (calls[call].TryRunAChunk(threadNumber))
            {
                nextCall = call + 1;
                return true;
            }
        }

        return false;
    }

    private bool AnyCallHasAChunkToTake()
    {
        foreach (var call in _calls)
        {
            if (call.HasAChunkToTake)
            {
                return true;
            }
        }

        return false;
    }

    // False once the scheduler is disposed and no call has a chunk left to take.
    private bool WaitForWork()
    {
        for (var round = 0; round < SpinRounds; round++)
        {
            if (AnyCallHasAChunkToTake())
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
            // Counted before the last look at the calls, and a caller puts its call where that look finds
            // it and publishes its chunks before it reads the count (each step with a full barrier), so one
            // of the two always sees the other: either this thread sees the work or the caller sees a
            // sleeper to wake.
            Interlocked.Increment(ref _sleepers);
            while (!AnyCallHasAChunkToTake() && !_disposed)
            {
                Monitor.Wait(_workGate);
            }

            Interlocked.Decrement(ref _sleepers);
        }

        return AnyCallHasAChunkToTake() || !_disposed;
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
}
