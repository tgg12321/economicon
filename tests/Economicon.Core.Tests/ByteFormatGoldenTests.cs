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
    private const int Limit = 4096;

    // Each kind's edges (zero, both ends, -1) and one value whose bytes all differ, which is what shows the
    // byte order.
    private static readonly GoldenValue[] FixedSizeValues =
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

    private static readonly byte[] BytesOfFf = [.. Enumerable.Repeat(byte.MaxValue, 0x0102)];

    // The kinds that carry their own size: nothing, one of each width of character, the longest ID, a block
    // long enough that both low bytes of its length differ, which is what shows the length's byte order.
    private static readonly GoldenValue[] VariableSizeValues =
    [
        Value(VariableSizeKind.OfText, "empty", static writer => writer.WriteText("")),
        Value(VariableSizeKind.OfText, "'hello'", static writer => writer.WriteText("hello")),
        Value(VariableSizeKind.OfText, "U+0000", static writer => writer.WriteText("\0")),
        Value(VariableSizeKind.OfText, "U+00E9 (two bytes)", static writer => writer.WriteText("é")),
        Value(VariableSizeKind.OfText, "U+20AC (three bytes)", static writer => writer.WriteText("€")),
        Value(VariableSizeKind.OfText, "U+1F600 (four bytes)", static writer => writer.WriteText("\U0001F600")),
        Value(VariableSizeKind.OfText, "U+10FFFF (the last character)", static writer => writer.WriteText("\U0010FFFF")),
        Value(VariableSizeKind.OfNamespacedId, "default", static writer => writer.WriteNamespacedId(default)),
        Value(VariableSizeKind.OfNamespacedId, "a:b", static writer => writer.WriteNamespacedId(new NamespacedId("a:b"))),
        Value(
            VariableSizeKind.OfNamespacedId,
            "base:grain_2.x-y",
            static writer => writer.WriteNamespacedId(new NamespacedId("base:grain_2.x-y"))),
        Value(
            VariableSizeKind.OfNamespacedId,
            "base: and 123 z (128 characters, the longest)",
            static writer => writer.WriteNamespacedId(new NamespacedId("base:" + new string('z', 123)))),
        Value(VariableSizeKind.OfBlock, "empty", static writer => writer.WriteBlock([])),
        Value(VariableSizeKind.OfBlock, "01 02 03", static writer => writer.WriteBlock([1, 2, 3])),
        Value(VariableSizeKind.OfBlock, "258 bytes of ff (length 0x0102)", static writer => writer.WriteBlock(BytesOfFf)),
        Value(VariableSizeKind.OfRawBytes(3), "01 02 03", static writer => writer.WriteRawBytes([1, 2, 3])),
        Value(VariableSizeKind.OfCount, "0", static writer => writer.WriteCount(0)),
        Value(
            VariableSizeKind.OfCount,
            "3, then its elements 01 02 03",
            static writer =>
            {
                writer.WriteCount(3);
                writer.WriteRawBytes([1, 2, 3]);
            }),
    ];

    // An Order whose bytes count up from 01 (its one bool aside, which can only be 00 or 01), so the golden
    // line shows each member where the declaration puts it, low byte first.
    private static readonly Order CountingUp = new()
    {
        Lane = 0x01,
        Shift = 0x02,
        Floor = 0x0403,
        Bench = 0x0605,
        Batch = 0x0A09_0807,
        Serial = 0x0E0D_0C0B,
        Quantity = 0x1615_1413_1211_100F,
        Stamp = 0x1E1D_1C1B_1A19_1817,
        Rush = true,
        Price = Fixed64.FromRaw(0x2726_2524_2322_2120),
        Buyer = EntityId.Parse("724183336#791555372"),
        Crate = new Crate(EntityId.Parse("858927408#926299444"), 0x3F3E_3D3C_3B3A_3938),
    };

    // Structs the build wrote the writer and reader of (the engine's own generator): their bytes are the
    // members' bytes in the order the struct declares them, a marked struct inside another in its place.
    private static readonly GoldenValue[] MarkedStructValues =
    [
        new("Order", "default", static writer => Order.Write(writer, default), CopyOrder),
        new(
            "Order",
            "bytes counting up from 01, Rush true (0x2b2a2928#0x2f2e2d2c buys; the crate is 0x33323130#0x37363534's)",
            static writer => Order.Write(writer, CountingUp),
            CopyOrder),
        new(
            "Crate",
            "16909060#84281096 (0x01020304#0x05060708) holding 0x0102",
            static writer => Crate.Write(writer, new Crate(EntityId.Parse("16909060#84281096"), 0x0102)),
            static (ref reader, _, writer) => Crate.Write(writer, Crate.Read(ref reader))),
    ];

    private static GoldenValue[] EveryValue => [.. FixedSizeValues, .. VariableSizeValues];

    [Test]
    public void FixedSizeKinds_WrittenOneValueALine_AreTheBytesOfTheGoldenFile() =>
        Golden.Verify(OneValueALine(FixedSizeValues), "ByteFormat.FixedSizeKinds");

    [Test]
    public void VariableSizeKinds_WrittenOneValueALine_AreTheBytesOfTheGoldenFile() =>
        Golden.Verify(OneValueALine(VariableSizeValues), "ByteFormat.VariableSizeKinds");

    [Test]
    public void MarkedStructs_WrittenOneValueALine_AreTheBytesOfTheGoldenFile() =>
        Golden.Verify(OneValueALine(MarkedStructValues), "ByteFormat.MarkedStructs");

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

    private static void CopyOrder(ref ByteReader reader, string name, ByteWriter writer) =>
        Order.Write(writer, Order.Read(ref reader));

    private static GoldenValue Value(FixedSizeKind kind, string label, Action<ByteWriter> write) =>
        new(kind.Name, label, write, kind.Copy);

    private static GoldenValue Value(VariableSizeKind kind, string label, Action<ByteWriter> write) =>
        new(kind.Name, label, write, kind.Copy);

    private static string OneValueALine(GoldenValue[] values)
    {
        var lines = new StringBuilder();
        foreach (var value in values)
        {
            lines.Append(value.Kind).Append(' ').Append(value.Label).Append(": ").Append(Hex(BytesOf(value))).Append('\n');
        }

        return lines.ToString();
    }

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
        foreach (var value in EveryValue)
        {
            value.Write(writer);
        }

        return writer.Written.ToArray();
    }

    private static void CopyEveryValue(ref ByteReader reader, ByteWriter copy)
    {
        foreach (var value in EveryValue)
        {
            value.Copy(ref reader, value.Label, copy);
        }
    }

    // Where the value that holds a byte of the sample starts: for a text or a block, at its length.
    private static int[] StartOfTheValueEachByteIsIn()
    {
        var starts = new List<int>();
        var start = 0;
        foreach (var value in EveryValue)
        {
            var size = BytesOf(value).Length;
            starts.AddRange(Enumerable.Repeat(start, size));
            start += size;
        }

        return [.. starts];
    }

    // A refusal counts when it is the format exception and points at the start of the value that was cut,
    // not at a later or earlier one.
    private static List<int> CutsNotRefusedWhereTheyFall(byte[] sample)
    {
        var startOfTheValue = StartOfTheValueEachByteIsIn();
        var notRefused = new List<int>();
        for (var cut = 0; cut < sample.Length; cut++)
        {
            try
            {
                var reader = new ByteReader(sample.AsSpan(0, cut));
                CopyEveryValue(ref reader, new ByteWriter(Limit));
                notRefused.Add(cut);
            }
            catch (ByteFormatException refusal) when (refusal.Offset == startOfTheValue[cut])
            {
                // Refused in the value the cut falls in.
            }
        }

        return notRefused;
    }

    private sealed record GoldenValue(string Kind, string Label, Action<ByteWriter> Write, CopyKind Copy);
}
