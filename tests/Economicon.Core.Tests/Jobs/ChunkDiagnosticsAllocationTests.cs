// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

// Allocation.Measure and ThreadAllocations each count the bytes of single threads, so nothing else may run
// beside this fixture.
[NonParallelizable]
public class ChunkDiagnosticsAllocationTests
{
    private const int WarmUpRuns = 50;
    private const int MeasuredRuns = 200;
    private const int ChunkCount = 64;

    // Fewer calls and lines than zones: threads that write lines at the same moment wait for each other,
    // and on a machine whose cores are all busy a waiting thread is slow to get a core back. This size stays
    // under half a second there (work/m1-jobs/progress.md, T5).
    private const int LogWarmUpRuns = 20;
    private const int LogMeasuredRuns = 60;
    private const int LoggedChunkCount = 8;

    // A system's chunks open zones every tick, so a byte here is a byte per tick on every thread.
    [TestCase(1)]
    [TestCase(8)]
    public void OpenZone_InsideAChunkAfterWarmUp_AllocatesNothingOnTheCallerOrOnAnyWorker(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);

        // The real time source, as a host passes it; the capacity is far below the zone count so the rings wrap.
        var profiler = new Profiler(TimeProvider.System, capacity: 16, threadCount) { Capturing = true };
        var job = new ZonedJob(profiler, threadCount, WarmUpRuns);

        var onTheCaller = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            job.BeforeCall(run);
            scheduler.Run(job, ChunkCount, chunkSize: 1);
        });

        Assert.Multiple(() =>
        {
            Assert.That(onTheCaller, Is.Zero);
            Assert.That(job.Allocations.BytesOnWorkers, Is.Zero);
            Assert.That(job.Allocations.ThreadsThatRanAChunk, Is.EqualTo(threadCount));
            Assert.That(profiler.ZonesClosed, Is.EqualTo((WarmUpRuns + MeasuredRuns) * ChunkCount));
        });
    }

    // Both ways a line is written: the typed call with an integer and a string, and a method the logging
    // package generates for a message without values. The stream takes every line of the run without growing.
    [TestCase(1)]
    [TestCase(8)]
    public void Write_InsideAChunkAfterWarmUp_AllocatesNothingOnTheCallerOrOnAnyWorker(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        using var output = new MemoryStream(new byte[1024 * 1024]);
        using var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        var job = new LoggingJob(log, threadCount, LogWarmUpRuns);

        var onTheCaller = Allocation.Measure(LogWarmUpRuns, LogMeasuredRuns, run =>
        {
            job.BeforeCall(run);
            job.Context.Tick = run;
            scheduler.Run(job, LoggedChunkCount, chunkSize: 1);
        });
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(onTheCaller, Is.Zero);
            Assert.That(job.Allocations.BytesOnWorkers, Is.Zero);
            Assert.That(job.Allocations.ThreadsThatRanAChunk, Is.EqualTo(threadCount));
            Assert.That(
                output.ToArray().AsSpan(0, (int)output.Position).Count((byte)'\n'),
                Is.EqualTo((LogWarmUpRuns + LogMeasuredRuns) * LoggedChunkCount * LoggingJob.LinesPerChunk));
        });
    }

    // A thread that logs waits in one place: where every buffer is full, because the stream has fallen behind
    // by all the log holds (work/m1-jobs/progress.md, T6). The wait itself must cost no bytes, and neither
    // must the buffers changing hands before it: it would land on the tick's thread at a moment nothing
    // chooses. Here the stream is held inside a write, so the wait is certain and not left to how the threads
    // happen to meet.
    [Test]
    public void Write_WhileEveryBufferIsFull_AllocatesNothingOnTheThreadThatWaits()
    {
        const int WarmUpLines = 1_000;
        // Twice what the log's buffers hold, so the thread is certain to find them all full.
        const int MeasuredLines = 20_000;
        using var output = new HeldStream();
        using var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        var logger = log.CreateLogger("testmod.pricing", new LogContext { Tick = 42, System = "pricing" });
        var warmedUp = false;
        var mayWrite = false;
        var allocated = -1L;
        var waiter = new Thread(() =>
        {
            // Before it is measured, so the call is compiled and a buffer has changed hands once.
            WriteLines(logger, WarmUpLines);
            Volatile.Write(ref warmedUp, true);
            while (!Volatile.Read(ref mayWrite))
            {
                Thread.SpinWait(1);
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            WriteLines(logger, MeasuredLines);
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        });

        output.Release();
        waiter.Start();
        SpinWait.SpinUntil(() => Volatile.Read(ref warmedUp));
        log.Flush();
        output.Hold();
        Volatile.Write(ref mayWrite, true);
        SpinWait.SpinUntil(() => waiter.ThreadState.HasFlag(ThreadState.WaitSleepJoin) || !waiter.IsAlive);
        var waited = waiter.IsAlive;
        output.Release();
        waiter.Join();
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(waited, Is.True, "The thread wrote every line without waiting.");
            Assert.That(allocated, Is.Zero);
            Assert.That(output.ToArray().AsSpan().Count((byte)'\n'), Is.EqualTo(WarmUpLines + MeasuredLines));
        });
    }

    private static void WriteLines(JsonLinesLogger logger, int count)
    {
        for (var line = 0; line < count; line++)
        {
            logger.Write(LogLevel.Information, "Priced chunk {Chunk} for {Owner}", line, "Ana");
        }
    }

    /// <summary>
    /// A job whose chunks do nothing but what a test measures. Every thread takes part in the first call and
    /// in the first measured one, so each has run the code before it is measured and each is measured.
    /// </summary>
    private abstract class MeasuredJob(int threadCount, int warmUpRuns) : ChunkJob
    {
        private readonly Rendezvous _rendezvous = new(threadCount);
        private bool _measuring;

        public ThreadAllocations Allocations { get; } = new(threadCount);

        public void BeforeCall(int run)
        {
            if (run == warmUpRuns)
            {
                _measuring = true;
                _rendezvous.Reset();
            }
        }

        public sealed override void RunChunk(in Chunk chunk)
        {
            if (_measuring)
            {
                Allocations.ChunkStarts(chunk.ThreadNumber);
            }

            _rendezvous.Arrive(chunk.ThreadNumber);
            Measured(chunk);
            if (_measuring)
            {
                Allocations.ChunkEnds(chunk.ThreadNumber);
            }
        }

        protected abstract void Measured(in Chunk chunk);
    }

    private sealed class ZonedJob(Profiler profiler, int threadCount, int warmUpRuns)
        : MeasuredJob(threadCount, warmUpRuns)
    {
        protected override void Measured(in Chunk chunk)
        {
            using (profiler.OpenZone("pricing", chunk))
            {
            }
        }
    }

    private sealed class LoggingJob : MeasuredJob
    {
        public const int LinesPerChunk = 2;

        private readonly JsonLinesLogger _logger;

        public LoggingJob(JsonLinesLog log, int threadCount, int warmUpRuns)
            : base(threadCount, warmUpRuns) => _logger = log.CreateLogger("testmod.pricing", Context);

        public LogContext Context { get; } = new() { System = "pricing" };

        protected override void Measured(in Chunk chunk)
        {
            _logger.Write(LogLevel.Information, "Priced chunk {Chunk} for {Owner}", chunk.Index, "Ana");
            LogMessages.MarketCleared(_logger);
        }
    }
}
