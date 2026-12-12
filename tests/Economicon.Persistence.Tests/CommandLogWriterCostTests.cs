// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What the command log costs a run: the writer puts its records in the stream as it goes, so what it holds
/// is bounded by the buffer it was built with however long the run is, and recording a tick's commands
/// allocates nothing.
/// </summary>
// Allocation.Measure counts one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class CommandLogWriterCostTests
{
    private const int WarmUpRuns = 100;
    private const int MeasuredRuns = 1_000;

    // A tick of a four-slot scenario: one command from each slot.
    private const int CommandsPerTick = 4;

    // The size the goal asks the bound to be shown at.
    private const long ManyCommands = 1_000_000;

    // Smaller than the default, to show the bound is the buffer the writer was built with and not a constant.
    private const int SmallBufferByteCapacity = 4 * 1024;

    [Test]
    public void BufferedByteCount_WhileRecording_StaysUnderTheBufferTheWriterWasBuiltWith()
    {
        var stream = new CountedBytes();
        using var writer = Logs.Writer(stream, bufferByteCapacity: SmallBufferByteCapacity);

        var mostBuffered = RecordedByteCountOf(writer, SmallBufferByteCapacity / Logs.RecordBytes * 10);

        Assert.Multiple(() =>
        {
            Assert.That(mostBuffered, Is.LessThan(SmallBufferByteCapacity));

            // It did fill the buffer: a bound nothing came near would prove nothing.
            Assert.That(mostBuffered, Is.GreaterThan(SmallBufferByteCapacity - Logs.RecordBytes));
            Assert.That(stream.WriteCount, Is.GreaterThan(1));
        });
    }

    [Test]
    [Category("Slow")]
    public void BufferedByteCount_WhileRecordingAMillionCommands_StaysUnderTheBufferHoweverManyAreRecorded()
    {
        var stream = new CountedBytes();
        using var writer = Logs.Writer(stream);

        var mostBuffered = RecordedByteCountOf(writer, ManyCommands);

        Assert.Multiple(() =>
        {
            Assert.That(mostBuffered, Is.LessThan(writer.BufferByteCapacity));
            Assert.That(writer.RecordedCommandCount, Is.EqualTo(ManyCommands));

            // Every record but the ones still buffered is in the stream already, so the writer's own memory
            // is the buffer and nothing else: a run of any length costs it the same.
            Assert.That(
                stream.ByteCount + writer.BufferedByteCount,
                Is.EqualTo(Logs.HeaderBytesOf(Logs.BytesOf()) + (ManyCommands * Logs.RecordBytes)));
        });
    }

    [Test]
    public void Record_OfATicksCommandsAfterWarmUp_AllocatesNothing()
    {
        var stream = new CountedBytes();
        using var writer = Logs.Writer(stream);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => RecordATicksCommands(writer, tick: 1));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // The measured runs did reach the stream, flushes and all: the bytes were not merely buffered.
            Assert.That(stream.WriteCount, Is.GreaterThan(1));
            Assert.That(
                writer.RecordedCommandCount,
                Is.EqualTo((WarmUpRuns + MeasuredRuns) * CommandsPerTick));
        });
    }

    [Test]
    public void Record_OfAPayloadOverTheLimitTheWriterWasBuiltWith_IsRefusedNamingBoth()
    {
        var stream = new CountedBytes();
        using var writer = Logs.Writer(stream, payloadByteLimit: 8);

        var refusal = Assert.Throws<ByteFormatException>(() =>
            writer.Record(new Command(Logs.Types[0], 0, 1, 0, new byte[9])));

        Assert.That(refusal.Message, Does.Contain("9 bytes").And.Contain("8 bytes"));
    }

    [Test]
    public void New_WithABufferTooSmallForOneRecord_IsRefusedNamingTheRecordsSize()
    {
        var stream = new CountedBytes();

        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() =>
            _ = Logs.Writer(stream, payloadByteLimit: 1024, bufferByteCapacity: 1024));

        Assert.That(refusal.Message, Does.Contain("1056 bytes"));
    }

    // The most bytes the writer held at any point while recording that many commands.
    private static int RecordedByteCountOf(CommandLogWriter writer, long commands)
    {
        var mostBuffered = 0;
        for (long i = 0; i < commands; i++)
        {
            writer.Record(new Command(Logs.Types[0], playerSlot: 0, targetTick: i, sequence: i, Logs.Payload));
            mostBuffered = int.Max(mostBuffered, writer.BufferedByteCount);
        }

        return mostBuffered;
    }

    private static void RecordATicksCommands(CommandLogWriter writer, long tick)
    {
        for (var slot = 0; slot < CommandsPerTick; slot++)
        {
            writer.Record(new Command(Logs.Types[0], slot, tick, sequence: tick, Logs.Payload));
        }
    }
}
