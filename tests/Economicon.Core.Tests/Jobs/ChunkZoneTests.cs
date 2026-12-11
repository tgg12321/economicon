// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

/// <summary>Zones opened inside chunks: each is recorded under the number of the thread that ran its chunk.</summary>
public class ChunkZoneTests
{
    private const int ThreadCount = 8;
    private const int ChunkCount = 64;

    [Test]
    public void OpenZone_InsideAChunk_RecordsTheZoneUnderTheNumberOfTheThreadThatRanIt()
    {
        using var scheduler = new JobScheduler(ThreadCount);
        var profiler = new Profiler(new FakeTime(), capacity: ChunkCount, ThreadCount) { Capturing = true };
        var job = new ZonedJob(profiler, ThreadCount, ChunkCount);

        using (profiler.OpenZone("tick"))
        {
            scheduler.Run(job, ChunkCount, chunkSize: 1);
        }

        var expected = Enumerable.Range(0, ChunkCount)
            .Select(chunk => new ZoneRecord(job.ZoneNames[chunk], Start: 0, Duration: 0)
            {
                ThreadNumber = job.ThreadNumberOfChunk[chunk],
            })
            .Append(new ZoneRecord("tick", Start: 0, Duration: 0) { ThreadNumber = 0 });
        Assert.Multiple(() =>
        {
            Assert.That(RecordsOf(profiler), Is.EquivalentTo(expected));
            Assert.That(job.ThreadNumberOfChunk.Distinct().Count(), Is.EqualTo(ThreadCount));
            Assert.That(profiler.ZonesClosed, Is.EqualTo(ChunkCount + 1));
        });
    }

    // Each thread has a ring of its own, so a busy thread cannot push out what another recorded, and the
    // records are read thread by thread, each thread's from its oldest.
    [Test]
    public void OpenZone_MoreClosedOnAThreadThanCapacity_KeepsEachThreadsLatestOldestFirst()
    {
        const int Capacity = 2;
        using var scheduler = new JobScheduler(ThreadCount);
        var profiler = new Profiler(new FakeTime(), Capacity, ThreadCount) { Capturing = true };
        var job = new ZonedJob(profiler, ThreadCount, ChunkCount);

        scheduler.Run(job, ChunkCount, chunkSize: 1);

        var expected = Enumerable.Range(0, ThreadCount).SelectMany(thread => job.ChunksOfThread[thread]
            .TakeLast(Capacity)
            .Select(chunk => new ZoneRecord(job.ZoneNames[chunk], Start: 0, Duration: 0) { ThreadNumber = thread }));
        Assert.Multiple(() =>
        {
            Assert.That(RecordsOf(profiler), Is.EqualTo(expected));
            Assert.That(profiler.ZonesClosed, Is.EqualTo(ChunkCount));
        });
    }

    [Test]
    public void Write_ZonesFromChunksOnEightThreads_GivesEachZoneTheTidOfItsThread_AndNoTwoThreadsOneTid()
    {
        using var scheduler = new JobScheduler(ThreadCount);
        var profiler = new Profiler(new FakeTime(), capacity: ChunkCount, ThreadCount) { Capturing = true };
        var job = new ZonedJob(profiler, ThreadCount, ChunkCount);
        using (profiler.OpenZone("tick"))
        {
            scheduler.Run(job, ChunkCount, chunkSize: 1);
        }

        using var trace = new MemoryStream();
        ChromeTrace.Write(profiler, trace);

        // A dictionary by name: it throws on a zone written twice.
        using var document = JsonDocument.Parse(trace.ToArray());
        var tidOfZone = document.RootElement.GetProperty("traceEvents").EnumerateArray()
            .ToDictionary(
                zone => zone.GetProperty("name").GetString()!, zone => zone.GetProperty("tid").GetInt32(),
                StringComparer.Ordinal);
        var chunks = Enumerable.Range(0, ChunkCount).ToArray();
        var tidOfChunk = chunks.Select(chunk => tidOfZone[job.ZoneNames[chunk]]).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(tidOfZone, Has.Count.EqualTo(ChunkCount + 1));
            Assert.That(tidOfChunk, Is.EqualTo(job.ThreadNumberOfChunk.Select(number => number + 1)));
            Assert.That(
                chunks.GroupBy(chunk => tidOfChunk[chunk]).Select(tid => tid.Select(chunk => job.ThreadOfChunk[chunk]).Distinct().Count()),
                Is.All.EqualTo(1),
                "threads sharing one tid");
            Assert.That(
                chunks.GroupBy(chunk => job.ThreadOfChunk[chunk]).Select(thread => thread.Select(chunk => tidOfChunk[chunk]).Distinct().Count()),
                Is.All.EqualTo(1),
                "tids of one thread");
            Assert.That(tidOfChunk.Distinct().Count(), Is.EqualTo(ThreadCount));
            Assert.That(tidOfZone["tick"], Is.EqualTo(1));
            Assert.That(
                chunks.Where(chunk => ReferenceEquals(job.ThreadOfChunk[chunk], Thread.CurrentThread)).Select(chunk => tidOfChunk[chunk]),
                Is.All.EqualTo(1));
        });
    }

    /// <summary>
    /// Each thread's ring read on its own, which is what a hitch is written from: the zones one tick closed
    /// are the ones each thread closed while it ran, and the sum across the rings cannot say which thread
    /// closed which (work/m2-run-reports/progress.md, T5).
    /// </summary>
    [Test]
    public void RecordsOn_EachThreadOfTheScheduler_AreThatThreadsZonesAloneAndCountedByZonesClosedOn()
    {
        using var scheduler = new JobScheduler(ThreadCount);
        var profiler = new Profiler(new FakeTime(), capacity: ChunkCount, ThreadCount) { Capturing = true };
        var job = new ZonedJob(profiler, ThreadCount, ChunkCount);

        scheduler.Run(job, ChunkCount, chunkSize: 1);

        Assert.Multiple(() =>
        {
            Assert.That(profiler.ThreadCount, Is.EqualTo(ThreadCount));
            for (var thread = 0; thread < ThreadCount; thread++)
            {
                var chunks = job.ChunksOfThread[thread];
                Assert.That(profiler.ZonesClosedOn(thread), Is.EqualTo(chunks.Count));
                Assert.That(
                    RecordsOn(profiler, thread),
                    Is.EqualTo(chunks.Select(chunk => new ZoneRecord(job.ZoneNames[chunk], Start: 0, Duration: 0)
                    {
                        ThreadNumber = thread,
                    })));
            }
        });
    }

    // What a hitch loses: a thread that closed more zones in one tick than its ring holds keeps the latest,
    // and the count it closed says how many went.
    [Test]
    public void RecordsOn_AThreadThatClosedMoreThanItsRingHolds_AreTheLatestWithZonesClosedOnCountingThemAll()
    {
        const int Capacity = 2;
        using var scheduler = new JobScheduler(ThreadCount);
        var profiler = new Profiler(new FakeTime(), Capacity, ThreadCount) { Capturing = true };
        var job = new ZonedJob(profiler, ThreadCount, ChunkCount);

        scheduler.Run(job, ChunkCount, chunkSize: 1);

        Assert.Multiple(() =>
        {
            for (var thread = 0; thread < ThreadCount; thread++)
            {
                var chunks = job.ChunksOfThread[thread];
                Assert.That(profiler.RecordCountOn(thread), Is.EqualTo(int.Min(chunks.Count, Capacity)));
                Assert.That(profiler.ZonesClosedOn(thread), Is.EqualTo(chunks.Count));
                Assert.That(
                    RecordsOn(profiler, thread).Select(record => record.Name),
                    Is.EqualTo(chunks.TakeLast(Capacity).Select(chunk => job.ZoneNames[chunk])));
            }
        });
    }

    [TestCase(-1)]
    [TestCase(ThreadCount)]
    public void ZonesClosedOn_AThreadTheProfilerWasNotMadeFor_ThrowsNamingTheThread(int thread)
    {
        var profiler = new Profiler(new FakeTime(), capacity: 4, ThreadCount);

        Assert.That(
            () => profiler.ZonesClosedOn(thread),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("thread"));
    }

    [Test]
    public void OpenZone_InsideAChunkWhileNotCapturing_RecordsNothingOnAnyThreadAndReadsNoTime()
    {
        using var scheduler = new JobScheduler(ThreadCount);
        var time = new FakeTime();
        var profiler = new Profiler(time, capacity: ChunkCount, ThreadCount);
        var job = new ZonedJob(profiler, ThreadCount, ChunkCount);

        scheduler.Run(job, ChunkCount, chunkSize: 1);

        Assert.Multiple(() =>
        {
            Assert.That(job.ThreadNumberOfChunk.Distinct().Count(), Is.EqualTo(ThreadCount));
            Assert.That(profiler.ZonesClosed, Is.Zero);
            Assert.That(profiler.RecordCount, Is.Zero);
            Assert.That(time.Reads, Is.Zero);
        });
    }

    // A boundary: the profiler has a ring for each thread it was made for and none beyond.
    [Test]
    public void OpenZone_InsideAChunkOnAThreadTheProfilerWasNotMadeFor_ThrowsSayingSo()
    {
        const int SchedulerThreads = 2;
        using var scheduler = new JobScheduler(SchedulerThreads);
        var profiler = new Profiler(new FakeTime(), capacity: 4);
        var job = new ZonedJob(profiler, SchedulerThreads, chunkCount: 8);

        Assert.That(
            () => scheduler.Run(job, count: 8, chunkSize: 1),
            Throws.TypeOf<ArgumentOutOfRangeException>()
                .With.Property("ParamName").EqualTo("chunk")
                .And.Message.Contains("thread 1").And.Message.Contains("made for 1"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_ThreadCountNotPositive_ThrowsNamingThreadCount(int threadCount)
    {
        Assert.That(
            () => new Profiler(new FakeTime(), capacity: 4, threadCount),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("threadCount"));
    }

    [Test]
    public void OpenZone_InsideAChunkWithNoName_ThrowsNamingName()
    {
        using var scheduler = new JobScheduler(threadCount: 1);
        var profiler = new Profiler(new FakeTime(), capacity: 4);
        var job = new ZonedJob(profiler, threadCount: 1, chunkCount: 1);
        job.ZoneNames[0] = null!;

        Assert.That(
            () => scheduler.Run(job, count: 1, chunkSize: 1),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("name"));
    }

    private static ZoneRecord[] RecordsOn(Profiler profiler, int thread)
    {
        var records = new ZoneRecord[profiler.RecordCountOn(thread)];
        for (var i = 0; i < records.Length; i++)
        {
            records[i] = profiler.GetRecordOn(thread, i);
        }

        return records;
    }

    private static ZoneRecord[] RecordsOf(Profiler profiler) =>
        [.. Enumerable.Range(0, profiler.RecordCount).Select(profiler.GetRecord)];

    /// <summary>
    /// Opens one zone in every chunk, named after the chunk, and keeps which thread ran it. Every thread of
    /// the scheduler takes part, so every thread's zones are there to be read.
    /// </summary>
    private sealed class ZonedJob : ChunkJob
    {
        private readonly Profiler _profiler;
        private readonly Rendezvous _rendezvous;

        public ZonedJob(Profiler profiler, int threadCount, int chunkCount)
        {
            _profiler = profiler;
            _rendezvous = new Rendezvous(threadCount);
            ZoneNames = [.. Enumerable.Range(0, chunkCount).Select(chunk => $"chunk{chunk}")];
            ThreadNumberOfChunk = new int[chunkCount];
            ThreadOfChunk = new Thread?[chunkCount];
            ChunksOfThread = [.. Enumerable.Range(0, threadCount).Select(_ => new List<int>())];
        }

        public string[] ZoneNames { get; }

        public int[] ThreadNumberOfChunk { get; }

        public Thread?[] ThreadOfChunk { get; }

        /// <summary>The chunks each thread ran, in the order it ran them; a list is written by its thread only.</summary>
        public List<int>[] ChunksOfThread { get; }

        public override void RunChunk(in Chunk chunk)
        {
            _rendezvous.Arrive(chunk.ThreadNumber);
            ThreadNumberOfChunk[chunk.Index] = chunk.ThreadNumber;
            ThreadOfChunk[chunk.Index] = Thread.CurrentThread;
            ChunksOfThread[chunk.ThreadNumber].Add(chunk.Index);
            using (_profiler.OpenZone(ZoneNames[chunk.Index], chunk))
            {
            }
        }
    }
}
