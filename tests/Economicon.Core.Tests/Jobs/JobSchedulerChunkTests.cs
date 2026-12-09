// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

public class JobSchedulerChunkTests
{
    // 32 threads in the slow tier: under a second on free cores, 1 to 5 s when other work holds them
    // (work/m1-jobs/progress.md, T5).
    private static readonly TestCaseData[] ThreadCounts =
    [
        new(1),
        new(2),
        new(8),
        new TestCaseData(32).SetCategory("Slow"),
    ];

    // Where the chunks fall is the root of "the same result with any number of cores": a chunk is the unit
    // partial results are combined by and the key of its random stream, so a boundary that moved with the
    // thread count would change the bits. Each case is checked against boundaries written out by hand, not
    // against another thread count, so all four being wrong in the same way would still fail.
    [TestCaseSource(nameof(ThreadCounts))]
    public void Run_TenElementsInChunksOfThree_GivesThreeFullChunksAndTheRemainder(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new BoundaryRecordingJob(chunkCount: 4);

        scheduler.Run(job, count: 10, chunkSize: 3);

        Assert.Multiple(() =>
        {
            Assert.That(job.Boundaries, Is.EqualTo("0-3 3-6 6-9 9-10"));
            Assert.That(job.TimesRun, Is.All.EqualTo(1));
        });
    }

    [TestCaseSource(nameof(ThreadCounts))]
    public void Run_ACountThatDividesEvenly_HasNoShortChunk(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new BoundaryRecordingJob(chunkCount: 3);

        scheduler.Run(job, count: 12, chunkSize: 4);

        Assert.Multiple(() =>
        {
            Assert.That(job.Boundaries, Is.EqualTo("0-4 4-8 8-12"));
            Assert.That(job.TimesRun, Is.All.EqualTo(1));
        });
    }

    // Many more chunks than threads, and a size that leaves a remainder: every chunk runs exactly once and
    // the chunks tile the elements with no gap and no overlap.
    [TestCaseSource(nameof(ThreadCounts))]
    public void Run_ManyChunks_RunsEachOnceAndTheyTileTheElements(int threadCount)
    {
        const int Count = 100_003;
        const int ChunkSize = 64;
        const int ChunkCount = 1_563;
        using var scheduler = new JobScheduler(threadCount);
        var job = new BoundaryRecordingJob(ChunkCount);

        scheduler.Run(job, Count, ChunkSize);

        Assert.Multiple(() =>
        {
            Assert.That(job.TimesRun, Is.All.EqualTo(1));
            Assert.That(job.Starts, Is.EqualTo(Enumerable.Range(0, ChunkCount).Select(chunk => chunk * ChunkSize)));
            Assert.That(job.Ends[..^1], Is.EqualTo(job.Starts[1..]));
            Assert.That(job.Ends[^1], Is.EqualTo(Count));
        });
    }

    [TestCaseSource(nameof(ThreadCounts))]
    public void Run_FewerElementsThanOneChunk_IsOneShortChunk(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new BoundaryRecordingJob(chunkCount: 1);

        scheduler.Run(job, count: 5, chunkSize: 1_024);

        Assert.Multiple(() =>
        {
            Assert.That(job.Boundaries, Is.EqualTo("0-5"));
            Assert.That(job.TimesRun, Is.All.EqualTo(1));
        });
    }

    // A store with no rows this tick is ordinary, not an error.
    [TestCaseSource(nameof(ThreadCounts))]
    public void Run_NoElements_RunsNoChunk(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new BoundaryRecordingJob(chunkCount: 1);

        scheduler.Run(job, count: 0, chunkSize: 16);

        Assert.That(job.TimesRun, Is.All.Zero);
    }

    // The largest count there is: the last chunk's end is the count itself, where adding a chunk size to its
    // start would have run past what an int holds.
    [Test]
    public void Run_TheLargestCount_EndsItsLastChunkAtTheCount()
    {
        using var scheduler = new JobScheduler(threadCount: 2);
        var job = new BoundaryRecordingJob(chunkCount: 3);

        scheduler.Run(job, count: int.MaxValue, chunkSize: 1_000_000_000);

        Assert.That(job.Boundaries, Is.EqualTo("0-1000000000 1000000000-2000000000 2000000000-2147483647"));
    }

    [Test]
    public void Run_ANegativeCount_Throws()
    {
        using var scheduler = new JobScheduler(threadCount: 2);

        Assert.That(
            () => scheduler.Run(new BoundaryRecordingJob(chunkCount: 1), count: -1, chunkSize: 16),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("count"));
    }

    [TestCase(0)]
    [TestCase(-4)]
    public void Run_AChunkSizeBelowOne_Throws(int chunkSize)
    {
        using var scheduler = new JobScheduler(threadCount: 2);

        Assert.That(
            () => scheduler.Run(new BoundaryRecordingJob(chunkCount: 1), count: 10, chunkSize),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("chunkSize"));
    }

    [Test]
    public void Run_NoJob_Throws()
    {
        using var scheduler = new JobScheduler(threadCount: 2);

        Assert.That(
            () => scheduler.Run(null!, count: 10, chunkSize: 3),
            Throws.TypeOf<ArgumentNullException>().With.Property("ParamName").EqualTo("job"));
    }

    /// <summary>Writes down where each chunk started and ended, and how many times it was run.</summary>
    private sealed class BoundaryRecordingJob(int chunkCount) : ChunkJob
    {
        public int[] Starts { get; } = new int[chunkCount];

        public int[] Ends { get; } = new int[chunkCount];

        public int[] TimesRun { get; } = new int[chunkCount];

        /// <summary>Every chunk as "start-end", in chunk order.</summary>
        public string Boundaries =>
            string.Join(' ', Starts.Select((start, chunk) => string.Create(CultureInfo.InvariantCulture, $"{start}-{Ends[chunk]}")));

        public override void RunChunk(in Chunk chunk)
        {
            Starts[chunk.Index] = chunk.Start;
            Ends[chunk.Index] = chunk.End;
            Interlocked.Increment(ref TimesRun[chunk.Index]);
        }
    }
}
