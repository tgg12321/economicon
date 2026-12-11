// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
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

    // Ten warm-up calls and a hundred measured ones over sixteen chunks each, so every thread of the pool
    // takes chunks of the measured calls and the answer is tens of arrays rather than one.
    private const int WarmUpRuns = 10;
    private const int MeasuredRuns = 100;
    private const int ChunksOfACall = 16;

    // What one of the arrays below costs its thread's count: its bytes and an array's 24-byte header, which
    // is what the runtime charges for it (measured in work/m1-acceptance/progress.md, T4).
    private const long ArrayAndItsHeader = ArrayBytes + 24;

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
    // Slow tier: it is the one test that spends the whole wait for the missing thread, 0.4 s on this PC and
    // more on a hosted runner of two cores, where the fast tier's second is the limit.
    [Test]
    [Category("Slow")]
    public void Read_MadeForMoreThreadsThanThePoolHas_RefusesSayingWhoArrived()
    {
        using var jobs = new JobScheduler(threadCount: 2);
        var workers = new WorkerBytes(jobs, threadCount: 3);

        Assert.That(
            () => workers.Read(),
            Throws.InvalidOperationException.With.Message.Contains("2 of the 3 threads"));
    }

    // The two together, which is how a tick is held to allocating nothing: the helper counts the thread it
    // runs the code on and reads the pool's threads through this reading, so bytes allocated on a worker are
    // on the answer even though the measuring thread cannot see them - and exactly those bytes, since the
    // answer is the arrays the workers' own chunks made and nothing else.
    [Test]
    public void MeasureEveryThread_OfAJobWhoseWorkersAllocate_AnswersTheirBytesAndNoneOfItsOwn()
    {
        using var jobs = new JobScheduler(Threads);
        var workers = new WorkerBytes(jobs, Threads);
        var job = new AllocatingOnTheWorkers(Threads, ArrayBytes);

        var allocated = Allocation.MeasureEveryThread(
            WarmUpRuns,
            MeasuredRuns,
            run =>
            {
                // Only the measured runs' chunks are counted, as only their bytes are on the answer, and
                // every call meets again, so no call is drained by the calling thread alone.
                job.Counting = run >= WarmUpRuns;
                job.NextCall();
                jobs.Run(job, ChunksOfACall, chunkSize: 1);
            },
            workers.Read);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnOtherThreads, Is.EqualTo(job.ChunksCounted * ArrayAndItsHeader));

            // Every worker of the pool ran a chunk of every measured call, so none of the answer rests on
            // which thread happened to take a chunk.
            Assert.That(job.ChunksCounted, Is.AtLeast(MeasuredRuns * (Threads - 1)));
            Assert.That(allocated.OnTheCallingThread, Is.Zero);
        });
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

    // An array in every chunk a worker runs, and nothing in the chunks the calling thread runs: every byte
    // of a call is then one a worker allocated. Each chunk writes only its own element, as a chunk may.
    private sealed class AllocatingOnTheWorkers(int threads, int bytes) : ChunkJob
    {
        private readonly Rendezvous _meeting = new(threads);
        private readonly byte[]?[] _kept = new byte[ChunksOfACall][];
        private int _chunksCounted;

        /// <summary>Whether the chunks from here on are counted: the measured runs' are.</summary>
        public bool Counting { get; set; }

        /// <summary>Called between two calls: the next call's chunks wait for each other again.</summary>
        public void NextCall() => _meeting.Reset();

        /// <summary>The chunks a worker ran while they were counted, one array each.</summary>
        public int ChunksCounted => Volatile.Read(ref _chunksCounted);

        public override void RunChunk(in Chunk chunk)
        {
            // Every call's chunks wait for each other, so every thread of the pool runs a chunk of every
            // call. Which thread takes which of the rest is chance, which is why the answer is read against
            // the chunks counted here.
            _meeting.Arrive(chunk.ThreadNumber);
            if (chunk.ThreadNumber == 0)
            {
                return;
            }

            if (Counting)
            {
                Interlocked.Increment(ref _chunksCounted);
            }

            _kept[chunk.Index] = new byte[bytes];
        }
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
