// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

public class JobSchedulerLifetimeTests
{
    // The host owns the thread count and hands it in; a count that names no thread at all is the host's
    // mistake, and it is told so before a single thread exists.
    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_AThreadCountBelowOne_Throws(int threadCount) =>
        Assert.That(
            () => new JobScheduler(threadCount),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("threadCount"));

    [TestCase(1)]
    [TestCase(8)]
    public void Run_AfterDispose_Throws(int threadCount)
    {
        var scheduler = new JobScheduler(threadCount);
        scheduler.Dispose();

        Assert.That(
            () => scheduler.Run(new CountingJob(), count: 10, chunkSize: 3),
            Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public void Dispose_Twice_IsTheSameAsOnce()
    {
        var scheduler = new JobScheduler(threadCount: 8);
        scheduler.Dispose();

        Assert.That(scheduler.Dispose, Throws.Nothing);
    }

    private sealed class CountingJob : ChunkJob
    {
        private int _chunks;

        public override void RunChunk(in Chunk chunk) => Interlocked.Increment(ref _chunks);
    }
}
