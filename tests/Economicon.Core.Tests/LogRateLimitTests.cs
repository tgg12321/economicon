// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core.Jobs;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// A log made with a limit writes that many lines in a tick and no more: the rest are counted, and the count
/// is one line of the log for each tick that dropped any.
/// </summary>
// Apart from the fixtures that run in parallel, as Allocation.Measure asks of a fixture that measures.
[NonParallelizable]
public class LogRateLimitTests
{
    private const long World = 7;
    private const int Limit = 3;

    [TestCase(Limit - 1, TestName = "{m}(below the limit)")]
    [TestCase(Limit, TestName = "{m}(at the limit)")]
    public void Write_NoMoreLinesInATickThanTheLimit_WritesEveryLineAndNoCount(int lines)
    {
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information, Limit) { Tick = 5 };

        WriteNumberedLines(log.CreateLogger("testmod.trade"), lines);
        log.Tick = 6;
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(LinesOf(output), Is.EqualTo(Enumerable.Range(0, lines).Select(line => TradeLine(tick: 5, line))));
            Assert.That(log.LinesWritten, Is.EqualTo(lines));
            Assert.That(log.LinesDropped, Is.Zero);
        });
    }

    [Test]
    public void Write_MoreLinesInATickThanTheLimit_WritesTheFirstOfThemAndTheCountOfTheRestWhenTheTickMovesOn()
    {
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information, Limit) { Tick = 5, System = "market" };
        var logger = log.CreateLogger("testmod.trade");

        WriteNumberedLines(logger, Limit + 2);
        log.Tick = 6;
        WriteNumberedLines(logger, 1);
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(LinesOf(output), Is.EqualTo(new[]
            {
                TradeLine(tick: 5, line: 0, system: "market"),
                TradeLine(tick: 5, line: 1, system: "market"),
                TradeLine(tick: 5, line: 2, system: "market"),
                CountLine(tick: 5, dropped: 2),
                TradeLine(tick: 6, line: 0, system: "market"),
            }));
            Assert.That(log.LinesWritten, Is.EqualTo(Limit + 1));
            Assert.That(log.LinesDropped, Is.EqualTo(2));
        });
    }

    [Test]
    public void Write_OverTheLimitInSomeTicks_WritesOneCountLineForEachTickThatDroppedAny()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, World, LogLevel.Information, Limit);
        var logger = log.CreateLogger("testmod.trade");

        log.Tick = 1;
        WriteNumberedLines(logger, Limit + 2);
        log.Tick = 2;
        WriteNumberedLines(logger, Limit);
        log.Tick = 3;
        WriteNumberedLines(logger, Limit + 1);

        // The last tick's count has no later tick to be written at: it is written when the log is closed.
        log.Dispose();

        Assert.That(LinesOf(output).Where(line => line.Contains("economicon.log", StringComparison.Ordinal)), Is.EqualTo(new[]
        {
            CountLine(tick: 1, dropped: 2),
            CountLine(tick: 3, dropped: 1),
        }));
        Assert.That(LinesOf(output), Has.Length.EqualTo((3 * Limit) + 2));
    }

    // The limit is the world's for the tick: a job's lines, which carry its own context, count against the
    // same limit as the lines of the thread the log belongs to.
    [Test]
    public void Write_ThroughALoggerWithAContextOfItsOwn_CountsAgainstTheSameLimit()
    {
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information, Limit) { Tick = 5 };
        var jobLogger = log.CreateLogger("testmod.pricing", new LogContext { Tick = 5, System = "pricing" });

        WriteNumberedLines(log.CreateLogger("testmod.trade"), Limit - 1);
        WriteNumberedLines(jobLogger, 3);
        log.Flush();

        Assert.That(LinesOf(output), Has.Length.EqualTo(Limit));
        Assert.That(log.LinesDropped, Is.EqualTo(2));
    }

    [Test]
    public void Write_BelowTheEnabledLevel_DoesNotCountAgainstTheLimit()
    {
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information, Limit);
        var logger = log.CreateLogger("testmod.trade");

        for (var line = 0; line < 10; line++)
        {
            logger.Write(LogLevel.Debug, "Considered every offer");
        }

        WriteNumberedLines(logger, Limit);
        log.Flush();

        Assert.That(LinesOf(output), Has.Length.EqualTo(Limit));
        Assert.That(log.LinesDropped, Is.Zero);
    }

    // A run sets the tick before each part of it (econ diag does): the same tick again is not a new tick.
    [Test]
    public void Tick_SetToTheTickItAlreadyIs_StartsNoNewCount()
    {
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information, Limit) { Tick = 5 };
        var logger = log.CreateLogger("testmod.trade");

        WriteNumberedLines(logger, Limit);
        log.Tick = 5;
        WriteNumberedLines(logger, 2);
        log.Flush();

        Assert.That(LinesOf(output), Has.Length.EqualTo(Limit));
        Assert.That(log.LinesDropped, Is.EqualTo(2));
    }

    [Test]
    public void Log_GeneratedMethodOverTheLimit_IsDroppedAndCountedToo()
    {
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information, linesPerTick: 1);
        var logger = log.CreateLogger("testmod.trade");

        LogMessages.MarketCleared(logger);
        LogMessages.MarketCleared(logger);
        log.Flush();

        Assert.That(LinesOf(output), Has.Length.EqualTo(1));
        Assert.That(log.LinesDropped, Is.EqualTo(1));
    }

    [Test]
    public void Write_ToALogMadeWithNoLimit_WritesEveryLine()
    {
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information);

        WriteNumberedLines(log.CreateLogger("testmod.trade"), 5_000);
        log.Flush();

        Assert.That(LinesOf(output), Has.Length.EqualTo(5_000));
        Assert.That((log.LinesWritten, log.LinesDropped), Is.EqualTo((5_000L, 0L)));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_LimitNotPositive_ThrowsNamingTheLimit(int linesPerTick)
    {
        Assert.That(
            () => new JsonLinesLog(Stream.Null, World, LogLevel.Information, linesPerTick),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("linesPerTick"));
    }

    // Eight threads at once: the count is kept where a line is admitted, so exactly the limit is written
    // whichever threads' lines they are, and every other line is counted.
    [Test]
    public void Write_FromChunksOnEightThreadsOverTheLimit_WritesExactlyTheLimitAndCountsTheRest()
    {
        const int ThreadCount = 8;
        const int ChunkCount = 64;
        const int ChunkLimit = 40;
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information, ChunkLimit) { Tick = 5 };
        using var scheduler = new JobScheduler(ThreadCount);
        var job = new LoggingJob(log.CreateLogger("testmod.pricing", new LogContext { Tick = 5, System = "pricing" }));

        scheduler.Run(job, ChunkCount, chunkSize: 1);
        log.Tick = 6;
        log.Flush();

        var lines = LinesOf(output);
        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Length.EqualTo(ChunkLimit + 1));
            Assert.That(lines[..ChunkLimit], Is.All.EqualTo(
                """{"world":7,"tick":5,"system":"pricing","entity":"","level":"info","category":"testmod.pricing","message":"Market cleared"}"""));
            Assert.That(lines[^1], Is.EqualTo(
                CountLine(tick: 5, dropped: 24, limit: ChunkLimit)));
            Assert.That(log.LinesDropped, Is.EqualTo(ChunkCount - ChunkLimit));
        });
    }

    [Test]
    public void Write_OverTheLimitEveryTickAfterWarmUp_AllocatesNothing()
    {
        // The stream grows on the log's own thread, which is not the thread measured.
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, World, LogLevel.Information, Limit);
        var logger = log.CreateLogger("testmod.trade");

        var allocated = Allocation.Measure(warmUpRuns: 100, measuredRuns: 1_000, tick =>
        {
            log.Tick = tick;
            WriteNumberedLines(logger, Limit + 2);
        });
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // Every tick's lines and, from the second tick on, the count of the tick before it.
            Assert.That(LinesOf(output), Has.Length.EqualTo((1_100 * Limit) + 1_099));
            Assert.That(log.LinesDropped, Is.EqualTo(1_100 * 2));
        });
    }

    private static void WriteNumberedLines(JsonLinesLogger logger, int lines)
    {
        for (var line = 0; line < lines; line++)
        {
            logger.Write(LogLevel.Information, "Trade {Number} cleared", line);
        }
    }

    private static string TradeLine(long tick, int line, string system = "") =>
        $$"""{"world":7,"tick":{{tick}},"system":"{{system}}","entity":"","level":"info","category":"testmod.trade","message":"Trade {{line}} cleared"}""";

    private static string CountLine(long tick, int dropped, int limit = Limit) =>
        $$"""{"world":7,"tick":{{tick}},"system":"","entity":"","level":"warn","category":"economicon.log","message":"Lines dropped over the limit of {{limit}} a tick: {{dropped}}"}""";

    private static string[] LinesOf(MemoryStream output) =>
        Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private sealed class LoggingJob(JsonLinesLogger logger) : ChunkJob
    {
        public override void RunChunk(in Chunk chunk) => LogMessages.MarketCleared(logger);
    }
}
