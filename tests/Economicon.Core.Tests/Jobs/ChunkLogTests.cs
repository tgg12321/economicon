// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Core.Jobs;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

/// <summary>Lines logged inside chunks: each is whole and carries the context of the job its chunk belongs to.</summary>
public class ChunkLogTests
{
    private const int ThreadCount = 8;

    // Enough lines to fill the log's 64 KiB buffer twice over, so lines meet where it is written out too,
    // and no more: threads writing at the same moment wait for each other, which is slow on a machine whose
    // cores are all busy (work/m1-jobs/progress.md, T5).
    private const int ChunkCount = 128;
    private const int LinesPerChunk = 4;

    private const long World = 7;

    [Test]
    public void Write_ThroughALoggerWithAContextOfItsOwn_CarriesThatContextAndNotTheLogs()
    {
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information) { Tick = 1, System = "market" };
        var ofTheJob = new LogContext { Tick = 42, System = "pricing" };
        var jobLogger = log.CreateLogger("testmod.pricing", ofTheJob);
        var logger = log.CreateLogger("testmod.trade");

        jobLogger.Write(LogLevel.Information, "Priced {Count} widgets", 12);
        LogMessages.MarketCleared(jobLogger);
        logger.Write(LogLevel.Information, "Market cleared");
        ofTheJob.Tick = 43;
        jobLogger.Write(LogLevel.Information, "Priced {Count} widgets", 13);
        log.Flush();

        Assert.That(TextOf(output), Is.EqualTo(
            """
            {"world":7,"tick":42,"system":"pricing","entity":"","level":"info","category":"testmod.pricing","message":"Priced 12 widgets"}
            {"world":7,"tick":42,"system":"pricing","entity":"","level":"info","category":"testmod.pricing","message":"Market cleared"}
            {"world":7,"tick":1,"system":"market","entity":"","level":"info","category":"testmod.trade","message":"Market cleared"}
            {"world":7,"tick":43,"system":"pricing","entity":"","level":"info","category":"testmod.pricing","message":"Priced 13 widgets"}

            """.ReplaceLineEndings("\n")));
    }

    // The calling thread sets the log's own tick and system while the workers write: a worker's line that
    // read them, and not its job's, would carry the caller's. Two calls, so a line also shows which call's
    // tick it was written under.
    [Test]
    public void Write_FromEveryChunkOnEightThreadsWhileTheCallingThreadLogsToo_WritesWholeLinesEachWithItsOwnContext()
    {
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information);
        using var scheduler = new JobScheduler(ThreadCount);
        var job = new LoggingJob(log, ThreadCount);

        job.Context.Tick = 42;
        scheduler.Run(job, ChunkCount, chunkSize: 1);
        job.Context.Tick = 43;
        scheduler.Run(job, ChunkCount, chunkSize: 1);
        log.Flush();

        long[] ticks = [42, 43];
        var fromTheChunks = ticks.SelectMany(tick => Enumerable.Range(0, ChunkCount).SelectMany(chunk =>
            Enumerable.Range(0, LinesPerChunk)
                .Select(line => LineOf(tick, "pricing", "testmod.pricing", $"Chunk {chunk} wrote line {line}"))
                .Append(LineOf(tick, "pricing", "testmod.pricing", "Market cleared"))));
        Assert.Multiple(() =>
        {
            Assert.That(
                LinesOf(output).Order(StringComparer.Ordinal),
                Is.EqualTo(fromTheChunks.Concat(job.LinesOfTheCaller).Order(StringComparer.Ordinal)));
            Assert.That(job.ThreadsThatWrote, Is.EqualTo(ThreadCount));
            Assert.That(job.LinesOfTheCaller, Is.Not.Empty);
        });
    }

    [Test]
    public void CreateLogger_NoContext_ThrowsNamingContext()
    {
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information);

        Assert.That(
            () => log.CreateLogger("testmod.pricing", null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("context"));
    }

    // What a line says, in one text a list of lines can be sorted and compared by.
    private static string LineOf(long tick, string system, string category, string message) =>
        string.Create(CultureInfo.InvariantCulture, $"world {World} tick {tick} system {system} category {category}: {message}");

    // Each line is parsed on its own: one torn in two or run into another is not a JSON object.
    private static string[] LinesOf(MemoryStream output) =>
        [.. TextOf(output).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(ReadLine)];

    private static string ReadLine(string json)
    {
        using var line = JsonDocument.Parse(json);
        var root = line.RootElement;
        Assert.That(root.GetProperty("world").GetInt64(), Is.EqualTo(World));
        Assert.That(root.GetProperty("level").GetString(), Is.EqualTo("info"));
        return LineOf(
            root.GetProperty("tick").GetInt64(),
            root.GetProperty("system").GetString()!,
            root.GetProperty("category").GetString()!,
            root.GetProperty("message").GetString()!);
    }

    private static string TextOf(MemoryStream output) =>
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(output.ToArray());

    /// <summary>
    /// Writes lines from every chunk through a logger that carries the job's context. The chunks the calling
    /// thread runs also write through the log's own logger, under a tick and system set there and then.
    /// </summary>
    private sealed class LoggingJob : ChunkJob
    {
        private const long FirstTickOfTheCaller = 1_000;

        private readonly JsonLinesLog _log;
        private readonly JsonLinesLogger _jobLogger;
        private readonly JsonLinesLogger _callerLogger;
        private readonly Rendezvous _rendezvous;
        private readonly bool[] _wrote;

        public LoggingJob(JsonLinesLog log, int threadCount)
        {
            _log = log;
            _jobLogger = log.CreateLogger("testmod.pricing", Context);
            _callerLogger = log.CreateLogger("testmod.tick");
            _rendezvous = new Rendezvous(threadCount);
            _wrote = new bool[threadCount];
        }

        public LogContext Context { get; } = new() { System = "pricing" };

        /// <summary>What the calling thread wrote under the log's own context; written by that thread only.</summary>
        public List<string> LinesOfTheCaller { get; } = [];

        public int ThreadsThatWrote => _wrote.Count(wrote => wrote);

        public override void RunChunk(in Chunk chunk)
        {
            _rendezvous.Arrive(chunk.ThreadNumber);
            _wrote[chunk.ThreadNumber] = true;
            for (var line = 0; line < LinesPerChunk; line++)
            {
                _jobLogger.Write(LogLevel.Information, "Chunk {Chunk} wrote line {Line}", chunk.Index, line);
            }

            LogMessages.MarketCleared(_jobLogger);
            if (chunk.ThreadNumber == 0)
            {
                WriteAsTheCaller(chunk.Index);
            }
        }

        private void WriteAsTheCaller(int chunk)
        {
            _log.Tick = FirstTickOfTheCaller + chunk;
            _log.System = "caller";
            _callerLogger.Write(LogLevel.Information, "The caller ran chunk {Chunk}", chunk);
            LinesOfTheCaller.Add(LineOf(_log.Tick, "caller", "testmod.tick", $"The caller ran chunk {chunk}"));
        }
    }
}
