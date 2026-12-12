// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The command log every run records (design section 4.7): what a writer puts in it, what a reader gets back,
/// and that the bytes are the documented ones.
/// </summary>
public class CommandLogTests
{
    private static readonly string[] ThreeCommands =
    [
        "tick 1 slot 0 sequence 0 play:post payload 01020304",
        "tick 1 slot 2 sequence 7 play:cancel payload 01020304",
        "tick 4 slot 0 sequence 1 play:post payload 01020304",
    ];

    private static readonly string[] OneCommandWithNoPayload = ["tick 2 slot 1 sequence 3 play:post payload "];

    [Test]
    public void TryReadNext_OfALogOfRecordedCommands_GivesBackEveryCommandAsItWasRecorded()
    {
        var log = Logs.BytesOf(
            (Tick: 1, Slot: 0, Sequence: 0, Type: 0),
            (Tick: 1, Slot: 2, Sequence: 7, Type: 1),
            (Tick: 4, Slot: 0, Sequence: 1, Type: 0));

        Assert.That(Logs.CommandsIn(log), Is.EqualTo(ThreeCommands));
    }

    [Test]
    public void TryReadNext_OfALogOfNoCommands_GivesBackNothingAndNamesTheTypesTheRunCarried()
    {
        var log = Logs.BytesOf();

        var reader = new CommandLogReader(log);
        var version = reader.Version;
        var types = reader.CommandTypes;
        var payloadByteLimit = reader.CommandPayloadByteLimit;
        var read = reader.TryReadNext(out _);

        Assert.Multiple(() =>
        {
            Assert.That(version, Is.EqualTo(1));
            Assert.That(types, Is.EqualTo(Logs.Types));
            Assert.That(payloadByteLimit, Is.EqualTo(Logs.PayloadByteLimit));
            Assert.That(read, Is.False);
        });
    }

    // The layout written out by hand rather than read from the writer, so a change to it fails this test
    // rather than hiding behind it (work/m2-play-sessions/progress.md, T5).
    [Test]
    public void Record_OfOneCommand_WritesTheDocumentedBytes()
    {
        var expected = new ByteWriter(limit: 128);
        expected.WriteRawBytes("ECMD"u8);
        expected.WriteByte(1);
        expected.WriteUInt32(Logs.PayloadByteLimit);
        expected.WriteCount(Logs.Types.Length);
        expected.WriteNamespacedId(Logs.Types[0]);
        expected.WriteNamespacedId(Logs.Types[1]);
        expected.WriteInt64(4);
        expected.WriteInt32(2);
        expected.WriteInt64(9);
        expected.WriteUInt64(Logs.Types[1].Key);
        expected.WriteBlock(Logs.Payload);

        var log = Logs.BytesOf((Tick: 4, Slot: 2, Sequence: 9, Type: 1));

        Assert.That(log, Is.EqualTo(expected.Written.ToArray()));
    }

    [Test]
    public void Record_OfOneCommandWithNoPayload_WritesARecordWithAnEmptyPayload()
    {
        using var into = new MemoryStream();
        using (var writer = Logs.Writer(into))
        {
            writer.Record(new Command(Logs.Types[0], playerSlot: 1, targetTick: 2, sequence: 3, payload: []));
        }

        Assert.That(Logs.CommandsIn(into.ToArray()), Is.EqualTo(OneCommandWithNoPayload));
    }

    [Test]
    public void Record_OfTheSameCommandsTwice_GivesByteIdenticalLogs()
    {
        (long Tick, int Slot, long Sequence, int Type)[] commands =
            [(1, 0, 0, 0), (1, 1, 0, 1), (2, 0, 1, 0)];

        var first = Logs.BytesOf(commands);
        var second = Logs.BytesOf(commands);

        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public void RecordedCommandCount_AfterRecording_IsHowManyCommandsTheLogHolds()
    {
        using var into = new MemoryStream();
        using var writer = Logs.Writer(into);

        writer.Record(new Command(Logs.Types[0], 0, 1, 0, Logs.Payload));
        writer.Record(new Command(Logs.Types[0], 0, 1, 1, Logs.Payload));

        Assert.That(writer.RecordedCommandCount, Is.EqualTo(2));
    }
}
