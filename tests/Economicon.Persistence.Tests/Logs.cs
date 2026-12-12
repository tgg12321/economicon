// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What the command log's tests share: the command types a log names, a writer over bytes a test keeps, a log
/// read back as one line of text per command, and the offsets of a log's own fields, so a test can change
/// one byte of a log and see it refused.
/// </summary>
/// <remarks>
/// The offsets are written out by hand rather than read from the writer, so a change to the documented layout
/// fails these tests rather than hiding behind it.
/// </remarks>
internal static class Logs
{
    /// <summary>The most payload bytes a command of these logs carries: a world's own default.</summary>
    internal const int PayloadByteLimit = 1024;

    /// <summary>Which byte of a log says what version of the layout it is written in.</summary>
    internal const int VersionAt = 4;

    /// <summary>How many bytes one record of these logs takes: its header and a payload of four bytes.</summary>
    internal const int RecordBytes =
        sizeof(long) + sizeof(int) + sizeof(long) + sizeof(ulong) + sizeof(uint) + 4;

    private const int PayloadByteLimitAt = VersionAt + sizeof(byte);

    // In a record: the tick, the player slot and the sequence come before the command type's key.
    private const int TypeKeyInARecordAt = sizeof(long) + sizeof(int) + sizeof(long);

    /// <summary>The command types these logs carry, in the order a module list hands them over.</summary>
    internal static readonly NamespacedId[] Types = [new("play:post"), new("play:cancel")];

    /// <summary>The payload of every command these tests record unless they say otherwise.</summary>
    internal static readonly byte[] Payload = [1, 2, 3, 4];

    /// <summary>A writer of a log into <paramref name="into"/>, with the defaults a run uses.</summary>
    internal static CommandLogWriter Writer(
        Stream into,
        int payloadByteLimit = PayloadByteLimit,
        int bufferByteCapacity = CommandLogWriter.DefaultBufferByteCapacity) =>
        new(into, Types, payloadByteLimit, bufferByteCapacity);

    /// <summary>
    /// The bytes of a log holding <paramref name="commands"/>, written and flushed: what a run leaves in a
    /// file.
    /// </summary>
    internal static byte[] BytesOf(params (long Tick, int Slot, long Sequence, int Type)[] commands)
    {
        using var into = new MemoryStream();
        using (var writer = Writer(into))
        {
            foreach (var (tick, slot, sequence, type) in commands)
            {
                writer.Record(new Command(Types[type], slot, tick, sequence, Payload));
            }
        }

        return into.ToArray();
    }

    /// <summary>The bytes of a log of no commands that names <paramref name="types"/> in its header.</summary>
    internal static byte[] BytesOfTypes(params NamespacedId[] types)
    {
        using var into = new MemoryStream();
        using (new CommandLogWriter(into, types, PayloadByteLimit, CommandLogWriter.DefaultBufferByteCapacity))
        {
        }

        return into.ToArray();
    }

    /// <summary>
    /// Every command of <paramref name="log"/> as one line of text: the tick, the player slot, the sequence,
    /// the command type and the payload bytes, which is everything a record holds.
    /// </summary>
    internal static string[] CommandsIn(ReadOnlySpan<byte> log)
    {
        var read = new List<string>();
        var reader = new CommandLogReader(log);
        while (reader.TryReadNext(out var command))
        {
            read.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence} "
                + $"{command.Type} payload {Convert.ToHexString(command.Payload)}"));
        }

        return [.. read];
    }

    /// <summary>
    /// The lengths <paramref name="whole"/> can be cut to and still read back whole, every length from none
    /// to all of it tried: a log that ends between two records, and nothing else.
    /// </summary>
    internal static int[] LengthsThatReadBack(byte[] whole)
    {
        var lengths = new List<int>();
        for (var length = 0; length <= whole.Length; length++)
        {
            if (ReadsBack(whole.AsSpan(0, length)))
            {
                lengths.Add(length);
            }
        }

        return [.. lengths];
    }

    /// <summary>Writes <paramref name="limit"/> where the log's header says what a command may carry.</summary>
    internal static void SetPayloadByteLimit(byte[] log, uint limit) =>
        BinaryPrimitives.WriteUInt32LittleEndian(log.AsSpan(PayloadByteLimitAt), limit);

    /// <summary>Writes <paramref name="key"/> as the command type of the log's first record.</summary>
    internal static void SetFirstRecordsTypeKey(byte[] log, ulong key) =>
        BinaryPrimitives.WriteUInt64LittleEndian(
            log.AsSpan(HeaderBytesOf(log) + TypeKeyInARecordAt), key);

    /// <summary>How many bytes the header of <paramref name="log"/> takes, read as its reader reads it.</summary>
    internal static int HeaderBytesOf(byte[] log)
    {
        var reader = new ByteReader(log);
        _ = reader.ReadRawBytes("the opening bytes", 4);
        _ = reader.ReadByte("format version");
        _ = reader.ReadUInt32("command payload byte limit");
        var count = reader.ReadCount("command types", int.MaxValue, sizeof(uint) + 1);
        for (var i = 0; i < count; i++)
        {
            _ = reader.ReadNamespacedId("command type");
        }

        return log.Length - reader.Remaining;
    }

    private static bool ReadsBack(ReadOnlySpan<byte> log)
    {
        try
        {
            var reader = new CommandLogReader(log);
            while (reader.TryReadNext(out _))
            {
            }

            return true;
        }
        catch (ByteFormatException)
        {
            // The one refusal a log may raise; anything else leaves the test as a failure.
            return false;
        }
    }
}
