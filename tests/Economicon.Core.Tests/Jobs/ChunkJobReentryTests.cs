// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

public class ChunkJobReentryTests
{
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(30);

    [TestCase(false, 1)]
    [TestCase(true, 1)]
    [TestCase(true, 0)]
    public void Run_WithAJobAlreadyRunning_RefusesOverlapAndCanRunAgain(bool separateSchedulers, int secondCount)
    {
        using var scheduler = new JobScheduler(threadCount: 2);
        using var another = new JobScheduler(threadCount: 1);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var job = new BlockingJob(entered, release);
        var secondScheduler = separateSchedulers ? another : scheduler;

        CallerThreads.RunEachOnItsOwn(callers: 2, caller =>
        {
            if (caller == 0)
            {
                scheduler.Run(job, count: 1, chunkSize: 1);
                return;
            }

            try
            {
                Assert.That(entered.Wait(GiveUpAfter), Is.True);
                Assert.That(
                    () => secondScheduler.Run(job, secondCount, chunkSize: 1),
                    Throws.InvalidOperationException.With.Message.Contains("already running").And.Message.Contains("each world"));
                // Refusing a call must not release the guard held by the original caller.
                Assert.That(() => secondScheduler.Run(job, count: 1, chunkSize: 1), Throws.InvalidOperationException);
            }
            finally
            {
                release.Set();
            }
        });

        secondScheduler.Run(job, count: 1, chunkSize: 1);

        Assert.That(job.ChunksRun, Is.EqualTo(2));
    }

    [TestCase(1)]
    [TestCase(2)]
    public void Run_AfterAChunkThrows_RunsTheSameJobAgain(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new CountingJob { Throw = true };
        Assert.That(() => scheduler.Run(job, count: 1, chunkSize: 1), Throws.TypeOf<ArithmeticException>());
        job.Throw = false;

        scheduler.Run(job, count: 1, chunkSize: 1);

        Assert.That(job.ChunksRun, Is.EqualTo(1));
    }

    [TestCase(1)]
    [TestCase(2)]
    public void Run_SequentialCalls_RunEveryChunk(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new CountingJob();

        scheduler.Run(job, count: 2, chunkSize: 1);
        scheduler.Run(job, count: 0, chunkSize: 1);
        scheduler.Run(job, count: 3, chunkSize: 1);

        Assert.That(job.ChunksRun, Is.EqualTo(5));
    }

    private sealed class BlockingJob(ManualResetEventSlim entered, ManualResetEventSlim release) : ChunkJob
    {
        private int _chunksRun;

        public int ChunksRun => _chunksRun;

        public override void RunChunk(in Chunk chunk)
        {
            if (Interlocked.Increment(ref _chunksRun) == 1)
            {
                entered.Set();
                Assert.That(release.Wait(GiveUpAfter), Is.True);
            }
        }
    }

    private sealed class CountingJob : ChunkJob
    {
        private int _chunksRun;

        public bool Throw { get; set; }

        public int ChunksRun => _chunksRun;

        public override void RunChunk(in Chunk chunk)
        {
            if (Throw)
            {
                throw new ArithmeticException("A chunk failed.");
            }

            Interlocked.Increment(ref _chunksRun);
        }
    }
}
