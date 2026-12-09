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

    // A system's chunks open zones every tick, so a byte here is a byte per tick on every thread.
    [TestCase(1)]
    [TestCase(8)]
    public void OpenZone_InsideAChunkAfterWarmUp_AllocatesNothingOnTheCallerOrOnAnyWorker(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);

        // The real time source, as a host passes it; the capacity is far below the zone count so the rings wrap.
        var profiler = new Profiler(TimeProvider.System, capacity: 16, threadCount);
        var job = new ZonedJob(profiler, threadCount);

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
        using var output = new MemoryStream(new byte[8 * 1024 * 1024]);
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        var job = new LoggingJob(log, threadCount);

        var onTheCaller = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            job.BeforeCall(run);
            job.Context.Tick = run;
            scheduler.Run(job, ChunkCount, chunkSize: 1);
        });
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(onTheCaller, Is.Zero);
            Assert.That(job.Allocations.BytesOnWorkers, Is.Zero);
            Assert.That(job.Allocations.ThreadsThatRanAChunk, Is.EqualTo(threadCount));
            Assert.That(
                output.ToArray().AsSpan(0, (int)output.Position).Count((byte)'\n'),
                Is.EqualTo((WarmUpRuns + MeasuredRuns) * ChunkCount * LoggingJob.LinesPerChunk));
        });
    }

    /// <summary>
    /// A job whose chunks do nothing but what a test measures. Every thread takes part in the first call and
    /// in the first measured one, so each has run the code before it is measured and each is measured.
    /// </summary>
    private abstract class MeasuredJob(int threadCount) : ChunkJob
    {
        private readonly Rendezvous _rendezvous = new(threadCount);
        private bool _measuring;

        public ThreadAllocations Allocations { get; } = new(threadCount);

        public void BeforeCall(int run)
        {
            if (run == WarmUpRuns)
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

    private sealed class ZonedJob(Profiler profiler, int threadCount) : MeasuredJob(threadCount)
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

        public LoggingJob(JsonLinesLog log, int threadCount)
            : base(threadCount) => _logger = log.CreateLogger("testmod.pricing", Context);

        public LogContext Context { get; } = new() { System = "pricing" };

        protected override void Measured(in Chunk chunk)
        {
            _logger.Write(LogLevel.Information, "Priced chunk {Chunk} for {Owner}", chunk.Index, "Ana");
            LogMessages.MarketCleared(_logger);
        }
    }
}
