// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

// Allocation.Measure and ThreadAllocations each count the bytes of single threads, so nothing else may run
// beside this fixture.
[NonParallelizable]
public class JobSchedulerAllocationTests
{
    private const int WarmUpRuns = 50;
    private const int MeasuredRuns = 200;
    private const int LastRun = WarmUpRuns + MeasuredRuns - 1;
    private const int Count = 4_000;
    private const int ChunkSize = 16;
    private const int ChunkCount = 250;

    // Long enough for the workers to give up looking for work and block, so the measured calls cover a
    // worker going to sleep and being woken as well as one that is still looking. Nothing fails if a worker
    // has not blocked by then.
    private const int SpinsWhileWorkersFallAsleep = 200_000;

    // A system makes a parallel call every tick, so a byte here is a byte per tick: on the calling thread,
    // or, unseen by it, on each worker. The caller's count covers the whole call; each worker's covers its
    // chunks and what the scheduler does on that thread between them and between calls.
    [TestCase(1)]
    [TestCase(8)]
    public void Run_AfterWarmUp_AllocatesNothingOnTheCallerOrOnAnyWorker(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new MeasuredJob(threadCount);

        var onTheCaller = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => RunOneTick(scheduler, job, run));

        Assert.Multiple(() =>
        {
            Assert.That(onTheCaller, Is.Zero);
            Assert.That(job.Allocations.BytesOnWorkers, Is.Zero);

            // What was measured is what was meant: every thread ran chunks inside the measured calls, and
            // every chunk of every call did its work.
            Assert.That(job.Allocations.ThreadsThatRanAChunk, Is.EqualTo(threadCount));
            Assert.That(job.ChunksRun, Is.EqualTo((WarmUpRuns + MeasuredRuns) * ChunkCount));
            Assert.That(job.Partials, Has.None.Zero);
        });
    }

    private static void RunOneTick(JobScheduler scheduler, MeasuredJob job, int run)
    {
        if (run == WarmUpRuns)
        {
            job.StartMeasuring();
        }

        if (run == LastRun)
        {
            Thread.SpinWait(SpinsWhileWorkersFallAsleep);
            job.MeetAgain();
        }

        job.Tick = run;
        scheduler.Run(job, Count, ChunkSize);
    }

    /// <summary>
    /// The work design section 4.5 describes, in small: each chunk draws from its own stream and folds what it
    /// draws into a partial of its own. Every thread takes part in the first call, in the first measured call
    /// and in the last, so each has run the code before it is measured and each is measured.
    /// </summary>
    private sealed class MeasuredJob(int threadCount) : ChunkJob
    {
        private static readonly WorldSeed Seed = new(7);
        private static readonly NamespacedId System = new("engine:measured-job");

        private readonly Rendezvous _rendezvous = new(threadCount);
        private bool _measuring;
        private int _chunksRun;

        public ThreadAllocations Allocations { get; } = new(threadCount);

        public long[] Partials { get; } = new long[ChunkCount];

        public long Tick { get; set; }

        public int ChunksRun => _chunksRun;

        public void StartMeasuring()
        {
            _measuring = true;
            _rendezvous.Reset();
        }

        public void MeetAgain() => _rendezvous.Reset();

        public override void RunChunk(in Chunk chunk)
        {
            if (_measuring)
            {
                Allocations.ChunkStarts(chunk.ThreadNumber);
            }

            _rendezvous.Arrive(chunk.ThreadNumber);
            var source = RandomSource.ForChunk(Seed, System, chunk.Index, Tick);
            var sum = 0L;
            for (var element = chunk.Start; element < chunk.End; element++)
            {
                sum += source.NextLong(1, 1_000);
            }

            Partials[chunk.Index] = sum;
            Interlocked.Increment(ref _chunksRun);
            if (_measuring)
            {
                Allocations.ChunkEnds(chunk.ThreadNumber);
            }
        }
    }
}
