// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

/// <summary>
/// The reading of a pool's worker threads' byte counts. Nothing but a thread itself can read its count, so
/// the reading runs as a chunk on every thread of the pool at once; what it answers is what a measurement
/// holds to the zero-byte rule beside the tick thread's own count.
/// </summary>
// The readings are of single threads, so nothing else may run beside this fixture: the runtime charges
// memory it shares between threads to whichever thread is calling (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class WorkerBytesTests
{
    private const int Threads = 4;

    // A chunk of this array is held until the test ends, so the collector cannot take it back before the
    // second reading: what a worker allocated is on its count whether the object lives or not, but a live
    // one says the allocation really happened.
    private const int ArrayBytes = 4_096;

    [Test]
    public void WorkerBytes_WithNoPool_ThrowsNamingJobs()
    {
        Assert.That(
            () => new WorkerBytes(jobs: null!, Threads),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("jobs"));
    }

    [Test]
    public void WorkerBytes_WithNoThread_ThrowsNamingTheThreadCount()
    {
        using var jobs = new JobScheduler(Threads);

        Assert.That(
            () => new WorkerBytes(jobs, threadCount: 0),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("threadCount"));
    }

    // A pool of one thread has no worker: every chunk runs on the thread that calls it, whose count the
    // caller reads itself.
    [Test]
    public void Read_OfAPoolOfOneThread_IsZeroBecauseItHasNoWorker()
    {
        using var jobs = new JobScheduler(threadCount: 1);
        var workers = new WorkerBytes(jobs, threadCount: 1);
        var kept = new byte[1][];

        var before = workers.Read();
        jobs.Run(new Allocating(kept, ArrayBytes), count: 1, chunkSize: 1);
        var after = workers.Read();

        Assert.That(after - before, Is.Zero);
        Assert.That(kept[0], Is.Not.Null);
    }

    // The bytes a tick allocates unseen by the thread that runs it: a closure, a boxed value or an array
    // made inside a chunk on a worker. A collection during play is the hitch the performance rule forbids,
    // whichever thread allocated.
    [Test]
    public void Read_AfterAWorkerAllocatedInAChunk_CountsWhatThatThreadAllocated()
    {
        using var jobs = new JobScheduler(Threads);
        var workers = new WorkerBytes(jobs, Threads);
        var kept = new byte[Threads][];
        var job = new Allocating(kept, ArrayBytes);

        var before = workers.Read();
        jobs.Run(job, Threads, chunkSize: 1);
        var after = workers.Read();

        // One array for each thread of the pool, the calling thread's own left out of the count: the
        // workers' three are what the reading answers.
        Assert.That(after - before, Is.AtLeast((Threads - 1) * (long)ArrayBytes));
        Assert.That(kept, Has.None.Null);
    }

    // The reading itself may not land on the count it answers: it runs a chunk on every worker, and a byte
    // allocated there would read as a byte of the work between two readings.
    [Test]
    public void Read_TwiceWithNoChunkInBetween_CountsNothingOfItsOwn()
    {
        using var jobs = new JobScheduler(Threads);
        var workers = new WorkerBytes(jobs, Threads);
        workers.Read();

        var before = workers.Read();
        var after = workers.Read();

        Assert.That(after - before, Is.Zero);
    }

    // Nothing but the pool's own threads is on the count, which a process-wide count could not promise: a
    // test host, a game's own threads and the runtime's allocate beside a measured tick.
    [Test]
    public void Read_WhileAThreadOutsideThePoolAllocated_CountsNoneOfIt()
    {
        using var jobs = new JobScheduler(Threads);
        var workers = new WorkerBytes(jobs, Threads);
        workers.Read();
        var kept = new byte[1][];

        var before = workers.Read();
        CallerThreads.RunEachOnItsOwn(callers: 1, _ => kept[0] = new byte[ArrayBytes]);
        var after = workers.Read();

        Assert.That(after - before, Is.Zero);
        Assert.That(kept[0], Is.Not.Null);
    }

    // A count made for more threads than the pool has would leave the measurement waiting for a thread that
    // does not exist; it says so instead of answering a count that is not of every thread.
    [Test]
    public void Read_MadeForMoreThreadsThanThePoolHas_RefusesSayingWhoArrived()
    {
        using var jobs = new JobScheduler(threadCount: 2);
        var workers = new WorkerBytes(jobs, threadCount: 3);

        Assert.That(
            () => workers.Read(),
            Throws.InvalidOperationException.With.Message.Contains("2 of the 3 threads"));
    }

    // A reading made for fewer threads than the pool has would read some of them and answer a count that
    // leaves the rest out. Which thread runs which chunk is chance, so the chunk is handed over here as the
    // scheduler hands it over.
    [Test]
    public void RunChunk_OnAThreadPastTheThreadsTheReadingWasMadeFor_RefusesNamingBoth()
    {
        var reading = new WorkerBytes.Reading(threadCount: 2);

        Assert.That(
            () => reading.RunChunk(new Chunk(index: 0, start: 0, end: 1, threadNumber: 2)),
            Throws.InvalidOperationException.With.Message.Contains("thread 2 of the pool, past the 2 threads"));
    }

    // Arrays made inside a chunk, one for each thread of the pool, so every thread's count rises by the
    // array's bytes. Each chunk writes only its own element, as a chunk may.
    private sealed class Allocating(byte[][] kept, int bytes) : ChunkJob
    {
        private readonly Rendezvous _meeting = new(kept.Length);

        public override void RunChunk(in Chunk chunk)
        {
            _meeting.Arrive(chunk.ThreadNumber);
            kept[chunk.Index] = new byte[bytes];
        }
    }
}
