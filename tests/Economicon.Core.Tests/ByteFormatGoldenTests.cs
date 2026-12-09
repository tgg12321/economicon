// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// The bytes of every kind, frozen in a committed file. Saves, replays and every hash of a world's state are
// made of these bytes, so they must be the same on Windows, Linux and macOS (CI runs this on all three) and
// must not change by accident: a changed byte here is a format change, and old files stop loading.
public class ByteFormatGoldenTests
{
    private const int Limit = 1024;

    // Each kind's edges (zero, both ends, -1) and one value whose bytes all differ, which is what shows the
    // byte order.
    private static readonly GoldenValue[] Values =
    [
        Value(FixedSizeKind.OfByte, "0", static writer => writer.WriteByte(0)),
        Value(FixedSizeKind.OfByte, "255", static writer => writer.WriteByte(byte.MaxValue)),
        Value(FixedSizeKind.OfSByte, "0", static writer => writer.WriteSByte(0)),
        Value(FixedSizeKind.OfSByte, "-128", static writer => writer.WriteSByte(sbyte.MinValue)),
        Value(FixedSizeKind.OfSByte, "127", static writer => writer.WriteSByte(sbyte.MaxValue)),
        Value(FixedSizeKind.OfSByte, "-1", static writer => writer.WriteSByte(-1)),
        Value(FixedSizeKind.OfInt16, "0", static writer => writer.WriteInt16(0)),
        Value(FixedSizeKind.OfInt16, "-32768", static writer => writer.WriteInt16(short.MinValue)),
        Value(FixedSizeKind.OfInt16, "32767", static writer => writer.WriteInt16(short.MaxValue)),
        Value(FixedSizeKind.OfInt16, "-1", static writer => writer.WriteInt16(-1)),
        Value(FixedSizeKind.OfInt16, "0x0102", static writer => writer.WriteInt16(0x0102)),
        Value(FixedSizeKind.OfUInt16, "0", static writer => writer.WriteUInt16(0)),
        Value(FixedSizeKind.OfUInt16, "65535", static writer => writer.WriteUInt16(ushort.MaxValue)),
        Value(FixedSizeKind.OfUInt16, "0x0102", static writer => writer.WriteUInt16(0x0102)),
        Value(FixedSizeKind.OfInt32, "0", static writer => writer.WriteInt32(0)),
        Value(FixedSizeKind.OfInt32, "-2147483648", static writer => writer.WriteInt32(int.MinValue)),
        Value(FixedSizeKind.OfInt32, "2147483647", static writer => writer.WriteInt32(int.MaxValue)),
        Value(FixedSizeKind.OfInt32, "-1", static writer => writer.WriteInt32(-1)),
        Value(FixedSizeKind.OfInt32, "0x01020304", static writer => writer.WriteInt32(0x0102_0304)),
        Value(FixedSizeKind.OfUInt32, "0", static writer => writer.WriteUInt32(0)),
        Value(FixedSizeKind.OfUInt32, "4294967295", static writer => writer.WriteUInt32(uint.MaxValue)),
        Value(FixedSizeKind.OfUInt32, "0x01020304", static writer => writer.WriteUInt32(0x0102_0304)),
        Value(FixedSizeKind.OfInt64, "0", static writer => writer.WriteInt64(0)),
        Value(FixedSizeKind.OfInt64, "-9223372036854775808", static writer => writer.WriteInt64(long.MinValue)),
        Value(FixedSizeKind.OfInt64, "9223372036854775807", static writer => writer.WriteInt64(long.MaxValue)),
        Value(FixedSizeKind.OfInt64, "-1", static writer => writer.WriteInt64(-1)),
        Value(FixedSizeKind.OfInt64, "0x0102030405060708", static writer => writer.WriteInt64(0x0102_0304_0506_0708)),
        Value(FixedSizeKind.OfUInt64, "0", static writer => writer.WriteUInt64(0)),
        Value(FixedSizeKind.OfUInt64, "18446744073709551615", static writer => writer.WriteUInt64(ulong.MaxValue)),
        Value(FixedSizeKind.OfUInt64, "0x0102030405060708", static writer => writer.WriteUInt64(0x0102_0304_0506_0708)),
        Value(FixedSizeKind.OfBool, "false", static writer => writer.WriteBool(false)),
        Value(FixedSizeKind.OfBool, "true", static writer => writer.WriteBool(true)),
        Value(FixedSizeKind.OfFixed64, "Zero", static writer => writer.WriteFixed64(Fixed64.Zero)),
        Value(FixedSizeKind.OfFixed64, "MinValue", static writer => writer.WriteFixed64(Fixed64.MinValue)),
        Value(FixedSizeKind.OfFixed64, "MaxValue", static writer => writer.WriteFixed64(Fixed64.MaxValue)),
        Value(FixedSizeKind.OfFixed64, "Epsilon", static writer => writer.WriteFixed64(Fixed64.Epsilon)),
        Value(FixedSizeKind.OfFixed64, "One", static writer => writer.WriteFixed64(Fixed64.One)),
        Value(FixedSizeKind.OfFixed64, "raw -1", static writer => writer.WriteFixed64(Fixed64.FromRaw(-1))),
        Value(FixedSizeKind.OfEntityId, "default", static writer => writer.WriteEntityId(default)),
        Value(FixedSizeKind.OfEntityId, "1#1", static writer => writer.WriteEntityId(EntityId.Parse("1#1"))),
        Value(
            FixedSizeKind.OfEntityId,
            "2147483647#4294967295",
            static writer => writer.WriteEntityId(EntityId.Parse("2147483647#4294967295"))),
        Value(
            FixedSizeKind.OfEntityId,
            "16909060#84281096 (0x01020304#0x05060708)",
            static writer => writer.WriteEntityId(EntityId.Parse("16909060#84281096"))),
    ];

    [Test]
    public void FixedSizeKinds_WrittenOneValueALine_AreTheBytesOfTheGoldenFile()
    {
        var lines = new StringBuilder();
        foreach (var value in Values)
        {
            lines.Append(value.Kind.Name).Append(' ').Append(value.Label).Append(": ").Append(Hex(BytesOf(value))).Append('\n');
        }

        Golden.Verify(lines.ToString(), "ByteFormat.FixedSizeKinds");
    }

    // Every golden value is one the reader takes, and taking it loses nothing: read and written again, the
    // sample is the same bytes, with none left over.
    [Test]
    public void GoldenSample_ReadAndWrittenAgain_IsTheSameBytes()
    {
        var sample = Sample();

        var copy = new ByteWriter(Limit);
        var reader = new ByteReader(sample);
        CopyEveryValue(ref reader, copy);
        reader.ExpectEnd();

        Assert.That(copy.Written.ToArray(), Is.EqualTo(sample));
    }

    // A file that stops anywhere short of its end - a download cut off, a disk that filled - must be turned
    // away at whichever value the cut falls in, never read as a shorter valid file.
    [Test]
    public void GoldenSample_CutShortAtAnyByte_IsRefusedInsideTheValueTheCutFallsIn()
    {
        var sample = Sample();

        Assert.That(CutsNotRefusedWhereTheyFall(sample), Is.Empty);
    }

    private static GoldenValue Value(FixedSizeKind kind, string label, Action<ByteWriter> write) =>
        new(kind, label, write);

    private static byte[] BytesOf(GoldenValue value)
    {
        var writer = new ByteWriter(Limit);
        value.Write(writer);
        return writer.Written.ToArray();
    }

    private static string Hex(byte[] bytes) =>
        string.Join(' ', bytes.Select(static one => one.ToString("x2", CultureInfo.InvariantCulture)));

    private static byte[] Sample()
    {
        var writer = new ByteWriter(Limit);
        foreach (var value in Values)
        {
            value.Write(writer);
        }

        return writer.Written.ToArray();
    }

    private static void CopyEveryValue(ref ByteReader reader, ByteWriter copy)
    {
        foreach (var value in Values)
        {
            value.Kind.Copy(ref reader, value.Label, copy);
        }
    }

    // A refusal counts when it is the format exception and points at a value that starts at or before the
    // cut: the value that was cut, not a later or earlier one.
    private static List<int> CutsNotRefusedWhereTheyFall(byte[] sample)
    {
        var notRefused = new List<int>();
        for (var cut = 0; cut < sample.Length; cut++)
        {
            try
            {
                var reader = new ByteReader(sample.AsSpan(0, cut));
                CopyEveryValue(ref reader, new ByteWriter(Limit));
                notRefused.Add(cut);
            }
            catch (ByteFormatException refusal) when (refusal.Offset <= cut && cut - refusal.Offset < sizeof(long))
            {
                // Refused in the value the cut falls in; no fixed-size kind is longer than eight bytes.
            }
        }

        return notRefused;
    }

    private sealed record GoldenValue(FixedSizeKind Kind, string Label, Action<ByteWriter> Write);
}
