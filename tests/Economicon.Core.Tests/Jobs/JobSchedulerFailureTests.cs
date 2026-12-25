// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

public class JobSchedulerFailureTests
{
    private const int ChunkSize = 4;
    private const int ChunksPerThread = 4;

    // A chunk that throws on a worker would otherwise end the process, or vanish. The caller gets the very
    // exception the chunk threw, and which one it gets when several chunks throw must not depend on which
    // thread was quickest: it is the lowest-numbered failing chunk's. With more than one thread that chunk
    // holds its exception back until a higher chunk has thrown, so "the first to throw" would be the wrong
    // one; with two threads the two cases put it once on the caller and once on the worker.
    [TestCase(1, 0)]
    [TestCase(1, 2)]
    [TestCase(2, 0)]
    [TestCase(2, 1)]
    [TestCase(8, 0)]
    [TestCase(8, 5)]
    [TestCase(32, 0, Category = "Slow")] // In the slow tier: under a second on free cores, 1 to 5 s when other work holds them (progress.md, T5).
    [TestCase(32, 17, Category = "Slow")]
    public void Run_SeveralChunksThrow_TheCallerGetsTheLowestNumberedChunksException(int threadCount, int firstFailingChunk)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new FailingJob(threadCount, firstFailingChunk);

        Assert.That(
            () => scheduler.Run(job, count: threadCount * ChunksPerThread * ChunkSize, ChunkSize),
            Throws.Exception.SameAs(job.Failures[firstFailingChunk]));
    }

    [TestCase(1)]
    [TestCase(8)]
    public void Run_AfterACallWhoseChunksThrew_RunsTheNextJobAsIfNothingHadHappened(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var failing = new FailingJob(threadCount, firstFailingChunk: 0);
        Assert.That(() => scheduler.Run(failing, count: threadCount * ChunksPerThread * ChunkSize, ChunkSize), Throws.Exception);
        var next = new CountingJob(chunkCount: 100);

        scheduler.Run(next, count: 100 * ChunkSize, ChunkSize);

        Assert.That(next.TimesRun, Is.All.EqualTo(1));
    }

    // A chunk is already one piece of a parallel call. Starting another from inside it would wait on threads
    // that are waiting on it, so it is refused, in words, wherever the chunk happens to run: on the thread
    // that made the outer call or on a worker.
    [TestCase(1, false)]
    [TestCase(8, false)]
    [TestCase(8, true)]
    public void Run_FromInsideAChunk_FailsAndSaysSo(int threadCount, bool onWorkers)
    {
        using var scheduler = new JobScheduler(threadCount);
        var inner = new CountingJob(chunkCount: 4);
        var outer = new NestingJob(scheduler, inner, threadCount, onWorkers);

        Assert.Multiple(() =>
        {
            Assert.That(
                () => scheduler.Run(outer, count: threadCount * ChunksPerThread * ChunkSize, ChunkSize),
                Throws.InvalidOperationException.With.Message.Contains("from inside a chunk"));
            Assert.That(inner.TimesRun, Is.All.Zero);
            Assert.That(outer.NestedCalls, Is.Positive);
        });
    }

    // The caller gets the chunk's own exception, thrown again on the caller's thread, so which thread raised
    // it is in nothing the caller can see. A crash report names the kind of thread an error came from
    // (Economicon.Reports), so the scheduler keeps it with the exception.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    public void ThreadOfTheFailingChunk_OfWhatTheCallerGot_IsTheThreadThatRanThatChunk(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new FailingJob(threadCount, firstFailingChunk: 0);

        var failure = Assert.Throws<InvalidOperationException>(
            () => scheduler.Run(job, count: threadCount * ChunksPerThread * ChunkSize, ChunkSize));

        Assert.That(JobScheduler.ThreadOfTheFailingChunk(failure!), Is.EqualTo(job.ThreadThatRan(chunk: 0)));
    }

    [Test]
    public void ThreadOfTheFailingChunk_OfAnExceptionNoChunkThrew_IsNothing() =>
        Assert.That(
            JobScheduler.ThreadOfTheFailingChunk(new InvalidOperationException("nothing ran it")), Is.Null);

    /// <summary>Every chunk from <c>firstFailingChunk</c> on throws an exception of its own.</summary>
    private sealed class FailingJob : ChunkJob
    {
        private readonly Rendezvous _rendezvous;
        private readonly int _threadCount;
        private readonly int _firstFailingChunk;
        private readonly int[] _ranOnThread;
        private int _higherChunksThatThrew;

        public FailingJob(int threadCount, int firstFailingChunk)
        {
            _rendezvous = new Rendezvous(threadCount);
            _threadCount = threadCount;
            _firstFailingChunk = firstFailingChunk;
            Failures = new InvalidOperationException[threadCount * ChunksPerThread];
            _ranOnThread = new int[Failures.Length];
            for (var chunk = 0; chunk < Failures.Length; chunk++)
            {
                Failures[chunk] = new InvalidOperationException($"Chunk {chunk} failed.");
                _ranOnThread[chunk] = -1;
            }
        }

        public InvalidOperationException[] Failures { get; }

        /// <summary>Which of the scheduler's threads ran that chunk, or -1 if none did.</summary>
        public int ThreadThatRan(int chunk) => Volatile.Read(ref _ranOnThread[chunk]);

        public override void RunChunk(in Chunk chunk)
        {
            Volatile.Write(ref _ranOnThread[chunk.Index], chunk.ThreadNumber);
            _rendezvous.Arrive(chunk.ThreadNumber);
            if (chunk.Index < _firstFailingChunk)
            {
                return;
            }

            if (chunk.Index > _firstFailingChunk)
            {
                Interlocked.Increment(ref _higherChunksThatThrew);
            }
            else if (_threadCount > 1)
            {
                // The time only bounds a broken scheduler; a working one always has a higher chunk to throw.
                SpinWait.SpinUntil(() => Volatile.Read(ref _higherChunksThatThrew) > 0, millisecondsTimeout: 30_000);
            }

            throw Failures[chunk.Index];
        }
    }

    private sealed class CountingJob(int chunkCount) : ChunkJob
    {
        public int[] TimesRun { get; } = new int[chunkCount];

        public override void RunChunk(in Chunk chunk) => Interlocked.Increment(ref TimesRun[chunk.Index]);
    }

    /// <summary>Makes a parallel call from inside its chunks: from the workers' chunks, or from the caller's.</summary>
    private sealed class NestingJob(JobScheduler scheduler, ChunkJob inner, int threadCount, bool onWorkers) : ChunkJob
    {
        private readonly Rendezvous _rendezvous = new(threadCount);
        private int _nestedCalls;

        public int NestedCalls => _nestedCalls;

        public override void RunChunk(in Chunk chunk)
        {
            _rendezvous.Arrive(chunk.ThreadNumber);
            if (chunk.ThreadNumber != 0 == onWorkers)
            {
                Interlocked.Increment(ref _nestedCalls);
                scheduler.Run(inner, count: 16, chunkSize: 4);
            }
        }
    }
}
