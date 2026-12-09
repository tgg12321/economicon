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
        var profiler = new Profiler(TimeProvider.System, capacity: 16, threadCount);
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
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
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

    // A thread that finds the log held has to wait for it, and the wait itself must cost no bytes: the first
    // time a thread blocks on a System.Threading.Lock it allocates (432 B, then 152 B for each further
    // thread; work/m1-jobs/progress.md, T5), which would land on a worker at a moment nothing chooses. Here
    // the log is held by a thread that is writing it out to a stream that does not return, so the wait is
    // certain and not left to how the threads happen to meet.
    [Test]
    public void Write_WhileAnotherThreadHoldsTheLog_AllocatesNothingOnTheThreadThatWaits()
    {
        using var output = new HeldStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        var logger = log.CreateLogger("testmod.pricing", new LogContext { Tick = 42, System = "pricing" });
        var wroteItsFirstLine = false;
        var mayWrite = false;
        var allocated = -1L;
        var waiter = new Thread(() =>
        {
            // Once before it is measured, so the call is compiled and its first use is behind it.
            logger.Write(LogLevel.Information, "Priced chunk {Chunk} for {Owner}", 1, "Ana");
            Volatile.Write(ref wroteItsFirstLine, true);
            while (!Volatile.Read(ref mayWrite))
            {
                Thread.SpinWait(1);
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            logger.Write(LogLevel.Information, "Priced chunk {Chunk} for {Owner}", 2, "Ana");
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        });
        var holder = new Thread(log.Flush);

        waiter.Start();
        SpinWait.SpinUntil(() => Volatile.Read(ref wroteItsFirstLine));
        output.HoldTheWriteOf(holder);
        Volatile.Write(ref mayWrite, true);
        SpinWait.SpinUntil(() => waiter.ThreadState.HasFlag(ThreadState.WaitSleepJoin));
        output.Release();
        waiter.Join();
        holder.Join();
        log.Flush();

        Assert.That(allocated, Is.Zero);
        Assert.That(output.Written.AsSpan().Count((byte)'\n'), Is.EqualTo(2));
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

    /// <summary>A stream whose first write does not return until the test lets it.</summary>
    private sealed class HeldStream : MemoryStream
    {
        private readonly ManualResetEventSlim _writing = new();
        private readonly ManualResetEventSlim _released = new();

        public byte[] Written => ToArray();

        /// <summary>Starts <paramref name="holder"/>, which writes the log out, and returns once it is inside the write.</summary>
        public void HoldTheWriteOf(Thread holder)
        {
            holder.Start();
            _writing.Wait();
        }

        public void Release() => _released.Set();

        public override void Write(byte[] buffer, int offset, int count)
        {
            _writing.Set();
            _released.Wait();
            base.Write(buffer, offset, count);
        }

        protected override void Dispose(bool disposing)
        {
            _writing.Dispose();
            _released.Dispose();
            base.Dispose(disposing);
        }
    }
}
