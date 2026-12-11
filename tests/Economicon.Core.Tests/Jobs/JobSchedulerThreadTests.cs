// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

public class JobSchedulerThreadTests
{
    private const int ChunkSize = 4;
    private const int LaterCalls = 1_000;

    // What the scheduler says about itself, which is what a profiler of its chunks' zones is made for: a
    // zone opened in a chunk is recorded under that chunk's thread number, so the profiler needs a ring for
    // each of them (work/m2-run-reports/progress.md, T6).
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    public void ThreadCount_OfASchedulerOfThatManyThreads_IsThatMany(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);

        Assert.That(scheduler.ThreadCount, Is.EqualTo(threadCount));
    }

    // The thread count counts the threads that run chunks, the calling thread among them: every one of them
    // takes a chunk when there is work for all, each under a number of its own, and the caller's is 0.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    [TestCase(32, Category = "Slow")] // In the slow tier: under a second on free cores, 1 to 5 s when other work holds them (progress.md, T5).
    public void Run_WithWorkForEveryThread_RunsChunksOnThatManyThreadsEachWithItsOwnNumber(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new ThreadRecordingJob(threadCount);

        scheduler.Run(job, count: threadCount * ChunkSize * 4, ChunkSize);

        Assert.Multiple(() =>
        {
            Assert.That(job.Threads, Has.None.Null);
            Assert.That(job.Threads, Is.Unique);
            Assert.That(job.Threads[0], Is.SameAs(Thread.CurrentThread));
            Assert.That(job.Strangers, Is.Zero);
        });
    }

    // The pool is fixed: the threads that ran the first call are the threads that run every later one. The
    // test counts the threads that run chunks, which are the only ones a scheduler has a use for, and not the
    // threads of the process, which the runtime starts and stops as it likes (work/m1-jobs/progress.md, T2).
    // Every call waits until a chunk has run under each thread number, so a thread made for a call cannot
    // slip by with no chunk to its name: it runs one under a number that is already another thread's, or
    // under one past the thread count.
    [Test]
    [Category("Slow")] // 1,000 meetings of 8 threads: 20 to 100 ms on free cores, 1.5 s when other work holds them.
    public void Run_AThousandMoreCalls_AreRunByTheSameThreads()
    {
        const int ThreadCount = 8;
        using var scheduler = new JobScheduler(ThreadCount);
        var job = new ThreadRecordingJob(ThreadCount);
        scheduler.Run(job, count: ThreadCount * ChunkSize * 4, ChunkSize);
        var firstCallThreads = job.Threads.ToArray();

        for (var call = 0; call < LaterCalls; call++)
        {
            job.MeetAgain();
            scheduler.Run(job, count: ThreadCount * ChunkSize * 4, ChunkSize);
        }

        Assert.Multiple(() =>
        {
            Assert.That(job.Strangers, Is.Zero);
            Assert.That(job.Threads, Is.EqualTo(firstCallThreads));
            Assert.That(job.ChunksRun, Is.EqualTo((LaterCalls + 1) * ThreadCount * 4));
            Assert.That(firstCallThreads.Select(thread => thread!.IsAlive), Is.All.True);
        });
    }

    // Disposing joins the workers: when it returns none of them is running any more.
    [Test]
    public void Dispose_StopsEveryWorker()
    {
        const int ThreadCount = 8;
        var scheduler = new JobScheduler(ThreadCount);
        var job = new ThreadRecordingJob(ThreadCount);
        scheduler.Run(job, count: ThreadCount * ChunkSize * 4, ChunkSize);

        scheduler.Dispose();

        Assert.That(job.Threads.Skip(1).Select(worker => worker!.IsAlive), Is.All.False);
    }

    // A scheduler nobody ever gave work to still has workers to stop, asleep since they were made.
    [Test]
    public void Dispose_BeforeAnyCall_Returns()
    {
        var scheduler = new JobScheduler(threadCount: 8);

        Assert.That(scheduler.Dispose, Throws.Nothing);
    }

    /// <summary>
    /// Writes down which thread ran chunks under each thread number, and counts the chunks run under a number
    /// that was another thread's before.
    /// </summary>
    private sealed class ThreadRecordingJob(int threadCount) : ChunkJob
    {
        private readonly Rendezvous _rendezvous = new(threadCount);
        private int _strangers;
        private int _chunksRun;

        public Thread?[] Threads { get; } = new Thread?[threadCount];

        public int Strangers => _strangers;

        public int ChunksRun => _chunksRun;

        /// <summary>Makes every thread take part in the next call too.</summary>
        public void MeetAgain() => _rendezvous.Reset();

        public override void RunChunk(in Chunk chunk)
        {
            var known = Threads[chunk.ThreadNumber];
            if (known is null)
            {
                Threads[chunk.ThreadNumber] = Thread.CurrentThread;
            }
            else if (!ReferenceEquals(known, Thread.CurrentThread))
            {
                Interlocked.Increment(ref _strangers);
            }

            Interlocked.Increment(ref _chunksRun);
            _rendezvous.Arrive(chunk.ThreadNumber);
        }
    }
}
