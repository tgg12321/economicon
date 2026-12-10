// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The log's stream is written by a thread of the log's own, so a thread that logs does not wait for the
/// stream. Each test holds the stream inside a write, as a disk that has stopped answering would.
/// </summary>
public class LogWriterThreadTests
{
    // How long a test waits for something that must happen before it fails. Never reached by a passing run,
    // so no result depends on how busy the machine is.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    [Test]
    public void Write_WhileTheStreamIsHeldInsideAWrite_ReturnsAndNothingReachesTheStreamUntilItIsReleased()
    {
        using var output = new HeldStream();
        using var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");
        var flusher = HoldTheStreamInsideAWrite(log, logger, output);
        var tick = new Thread(() => WriteLines(logger, "tick", count: 100));

        tick.Start();
        var returned = tick.Join(Patience);
        var reachedTheStreamWhileHeld = output.Length;
        output.Release();
        tick.Join();
        flusher.Join();

        Assert.Multiple(() =>
        {
            Assert.That(returned, Is.True, "The log calls did not return while the stream was held.");
            Assert.That(reachedTheStreamWhileHeld, Is.Zero);
        });
    }

    // Fewer lines than the log's buffers hold, so neither thread waits for the stream.
    [Test]
    public void Write_FromTwoThreadsWhileTheStreamIsHeld_ReachesTheStreamOnceEachInTheOrderEachThreadWroteThem()
    {
        using var output = new HeldStream();
        using var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");
        var flusher = HoldTheStreamInsideAWrite(log, logger, output);
        var first = new Thread(() => WriteLines(logger, "first", count: 500));
        var second = new Thread(() => WriteLines(logger, "second", count: 500));

        first.Start();
        second.Start();
        var returned = first.Join(Patience) && second.Join(Patience);
        output.Release();
        first.Join();
        second.Join();
        flusher.Join();
        log.Flush();

        var messages = MessagesOf(output);
        Assert.Multiple(() =>
        {
            Assert.That(returned, Is.True, "The log calls did not return while the stream was held.");
            Assert.That(NumbersOf(messages, "first"), Is.EqualTo(Enumerable.Range(0, 500)));
            Assert.That(NumbersOf(messages, "second"), Is.EqualTo(Enumerable.Range(0, 500)));
            Assert.That(messages, Has.Length.EqualTo(1_001));
        });
    }

    [Test]
    public void Flush_WhileTheStreamIsHeld_ReturnsOnlyOnceTheLinesBeforeItAreInTheStream()
    {
        using var output = new HeldStream();
        using var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");
        WriteLines(logger, "tick", count: 3);
        var flusher = new Thread(log.Flush);

        flusher.Start();
        output.WaitUntilAWriteIsHeld();
        SpinWait.SpinUntil(() => IsWaiting(flusher) || !flusher.IsAlive, Patience);
        var waitedForTheStream = flusher.IsAlive;
        var reachedTheStreamWhileHeld = output.Length;
        output.Release();
        flusher.Join();

        Assert.Multiple(() =>
        {
            Assert.That(waitedForTheStream, Is.True, "Flush returned while the stream was held.");
            Assert.That(reachedTheStreamWhileHeld, Is.Zero);
            Assert.That(NumbersOf(MessagesOf(output), "tick"), Is.EqualTo(Enumerable.Range(0, 3)));
        });
    }

    // Falling behind: the stream is held for longer than the log's buffers have room. The log takes lines
    // until they are full, and from there the thread that logs waits for the writer; no line is lost
    // (work/m1-jobs/progress.md, T6).
    [Test]
    public void Write_MoreThanTheBuffersHoldWhileTheStreamIsHeld_WaitsForTheWriterAndEveryLineArrives()
    {
        // Twice what the log's buffers hold, at about a hundred bytes a line.
        const int Lines = 20_000;
        using var output = new HeldStream();
        using var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");
        var flusher = HoldTheStreamInsideAWrite(log, logger, output);
        var written = new LineCount();
        var tick = new Thread(() => WriteLines(logger, "tick", Lines, written));

        tick.Start();
        SpinWait.SpinUntil(() => IsWaiting(tick) || !tick.IsAlive, Patience);
        var waited = tick.IsAlive;
        var writtenBeforeItWaited = written.Read();
        var reachedTheStreamWhileHeld = output.Length;
        output.Release();
        tick.Join();
        flusher.Join();
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(waited, Is.True, "The thread wrote every line without waiting.");
            Assert.That(writtenBeforeItWaited, Is.InRange(1, Lines - 1));
            Assert.That(reachedTheStreamWhileHeld, Is.Zero);
            Assert.That(NumbersOf(MessagesOf(output), "tick"), Is.EqualTo(Enumerable.Range(0, Lines)));
        });
    }

    [Test]
    public void Dispose_WithLinesNotYetInTheStream_WritesThemOnTheLogsOwnThreadAndEndsIt()
    {
        using var output = new HeldStream();
        output.Release();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        WriteLines(log.CreateLogger("testmod.trade"), "tick", count: 3);

        log.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(NumbersOf(MessagesOf(output), "tick"), Is.EqualTo(Enumerable.Range(0, 3)));
            Assert.That(output.WrittenBy, Is.Not.Null.And.Not.SameAs(Thread.CurrentThread));
            Assert.That(output.WrittenBy!.IsAlive, Is.False);
        });
    }

    [Test]
    public void Dispose_ASecondTime_DoesNothing()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        WriteLines(log.CreateLogger("testmod.trade"), "tick", count: 3);
        log.Dispose();
        var written = output.Length;

        log.Dispose();

        Assert.That(output.Length, Is.EqualTo(written));
    }

    [Test]
    public void Write_AfterDispose_ThrowsObjectDisposedException()
    {
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        var logger = log.CreateLogger("testmod.trade");
        log.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(() => logger.Write(LogLevel.Information, "Market cleared"), Throws.TypeOf<ObjectDisposedException>());
            Assert.That(() => LogMessages.MarketCleared(logger), Throws.TypeOf<ObjectDisposedException>());
        });
    }

    // The stream fails on the log's own thread, where nothing could catch it: the threads that use the log
    // get the failure, from the next call that waits for the stream.
    [Test]
    public void Flush_AfterTheStreamFailedAWrite_ThrowsTheStreamsFailure_AndSoDoesDispose()
    {
        using var output = new FullDisk();
        var log = new JsonLinesLog(output, world: 7, LogLevel.Information);
        WriteLines(log.CreateLogger("testmod.trade"), "tick", count: 3);

        Assert.Multiple(() =>
        {
            Assert.That(log.Flush, Throws.TypeOf<IOException>().With.Message.EqualTo("The disk is full."));
            Assert.That(log.Dispose, Throws.TypeOf<IOException>().With.Message.EqualTo("The disk is full."));
        });
    }

    /// <summary>
    /// Writes one line and starts a thread that flushes it, and returns once the log's writer is inside the
    /// stream's write, where it stays until the stream is released; so does the flush.
    /// </summary>
    private static Thread HoldTheStreamInsideAWrite(JsonLinesLog log, JsonLinesLogger logger, HeldStream output)
    {
        logger.Write(LogLevel.Information, "Held");
        var flusher = new Thread(log.Flush);
        flusher.Start();
        output.WaitUntilAWriteIsHeld();
        return flusher;
    }

    private static void WriteLines(JsonLinesLogger logger, string writer, int count, LineCount? written = null)
    {
        for (var number = 0; number < count; number++)
        {
            logger.Write(LogLevel.Information, "Line {Number} of {Writer}", number, writer);
            written?.Add();
        }
    }

    private static bool IsWaiting(Thread thread) => thread.ThreadState.HasFlag(ThreadState.WaitSleepJoin);

    // Each line is parsed on its own: one torn in two or run into another is not a JSON object.
    private static string[] MessagesOf(HeldStream output) =>
    [
        .. new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
            .GetString(output.ToArray())
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(MessageOf),
    ];

    private static string MessageOf(string json)
    {
        using var line = JsonDocument.Parse(json);
        return line.RootElement.GetProperty("message").GetString()!;
    }

    /// <summary>The numbers of the lines <paramref name="writer"/> wrote, in the order they are in the stream.</summary>
    private static IEnumerable<int> NumbersOf(string[] messages, string writer) => messages
        .Where(message => message.EndsWith(" of " + writer, StringComparison.Ordinal))
        .Select(message => int.Parse(message.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture));

    private sealed class FullDisk : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("The disk is full.");
    }

    /// <summary>How many lines a thread has written so far, read by the test's thread while it writes.</summary>
    private sealed class LineCount
    {
        private int _lines;

        public void Add() => Interlocked.Increment(ref _lines);

        public int Read() => Volatile.Read(ref _lines);
    }
}
