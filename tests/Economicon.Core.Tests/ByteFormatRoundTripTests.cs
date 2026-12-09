// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Whatever is written must read back as the same value, for every value a kind can hold and not only the
// ones someone thought of: saves, replays and orders from other players all go through these few methods.
public class ByteFormatRoundTripTests
{
    private const int Limit = 256;

    // The most bytes a text or a block may have in these tests; the generators stay inside it and the edges
    // sit on it exactly.
    private const int LengthLimit = 64;

    private const int MostBytesInACharacter = 4;

    // Any text .NET can hold that is also Unicode: characters of one, two, three and four bytes, and never
    // half of a surrogate pair.
    private static readonly Gen<string> AnyText =
        Gen.OneOf(Gen.Int[0x00, 0x7F], Gen.Int[0x80, 0x7FF], Gen.Int[0x800, 0xD7FF], Gen.Int[0xE000, 0x10FFFF])
            .Array[0, LengthLimit / MostBytesInACharacter]
            .Select(static characters => string.Concat(characters.Select(char.ConvertFromUtf32)));

    // One side of an ID, from the characters the ID rule allows.
    private static readonly Gen<string> IdPart =
        Gen.Char["abcdefghijklmnopqrstuvwxyz0123456789_-."].Array[1, 20].Select(static part => new string(part));

    private delegate T Read<out T>(ref ByteReader reader);

    [Test]
    public void Byte_AnyValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges(Gen.Byte, byte.MinValue, byte.MaxValue),
            static (writer, value) => writer.WriteByte(value),
            static (ref reader) => reader.ReadByte("value"));

    [Test]
    public void SByte_AnyValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges<sbyte>(Gen.SByte, 0, sbyte.MinValue, sbyte.MaxValue, -1),
            static (writer, value) => writer.WriteSByte(value),
            static (ref reader) => reader.ReadSByte("value"));

    [Test]
    public void Int16_AnyValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges<short>(Gen.Short, 0, short.MinValue, short.MaxValue, -1),
            static (writer, value) => writer.WriteInt16(value),
            static (ref reader) => reader.ReadInt16("value"));

    [Test]
    public void UInt16_AnyValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges(Gen.UShort, ushort.MinValue, ushort.MaxValue),
            static (writer, value) => writer.WriteUInt16(value),
            static (ref reader) => reader.ReadUInt16("value"));

    [Test]
    public void Int32_AnyValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges(Gen.Int, 0, int.MinValue, int.MaxValue, -1),
            static (writer, value) => writer.WriteInt32(value),
            static (ref reader) => reader.ReadInt32("value"));

    [Test]
    public void UInt32_AnyValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges(Gen.UInt, uint.MinValue, uint.MaxValue),
            static (writer, value) => writer.WriteUInt32(value),
            static (ref reader) => reader.ReadUInt32("value"));

    [Test]
    public void Int64_AnyValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges(Gen.Long, 0, long.MinValue, long.MaxValue, -1),
            static (writer, value) => writer.WriteInt64(value),
            static (ref reader) => reader.ReadInt64("value"));

    [Test]
    public void UInt64_AnyValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges(Gen.ULong, ulong.MinValue, ulong.MaxValue),
            static (writer, value) => writer.WriteUInt64(value),
            static (ref reader) => reader.ReadUInt64("value"));

    [Test]
    public void Bool_EitherValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            Gen.Bool,
            static (writer, value) => writer.WriteBool(value),
            static (ref reader) => reader.ReadBool("value"));

    [Test]
    public void Fixed64_AnyValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges(
                Gen.Long.Select(Fixed64.FromRaw),
                Fixed64.Zero,
                Fixed64.MinValue,
                Fixed64.MaxValue,
                Fixed64.Epsilon,
                Fixed64.FromRaw(-1)),
            static (writer, value) => writer.WriteFixed64(value),
            static (ref reader) => reader.ReadFixed64("value"));

    [Test]
    public void EntityId_AnyValue_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges(
                Gen.Select(Gen.Int[0, int.MaxValue], Gen.UInt, static (slot, reuse) => EntityId.Parse($"{slot}#{reuse}")),
                default,
                EntityId.Parse("2147483647#4294967295")),
            static (writer, value) => writer.WriteEntityId(value),
            static (ref reader) => reader.ReadEntityId("value"));

    [Test]
    public void Text_AnyText_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges(
                AnyText,
                "",
                new string('a', LengthLimit),
                "\u00E9\u20AC\U0001F600",
                string.Concat(Enumerable.Repeat("\U0001F600", LengthLimit / MostBytesInACharacter)),
                "\0"),
            static (writer, value) => writer.WriteText(value),
            static (ref reader) => reader.ReadText("value", LengthLimit));

    // The length in front of a text counts its bytes, not its characters: the reader has to know how far the
    // text goes before it can know what the text says.
    [Test]
    public void WriteText_OfCharactersOfSeveralBytes_PutsTheByteLengthThenTheUtf8Bytes()
    {
        var writer = new ByteWriter(Limit);

        writer.WriteText("a\u00E9\u20AC");

        Assert.That(
            writer.Written.ToArray(),
            Is.EqualTo(new byte[] { 6, 0, 0, 0, (byte)'a', 0xC3, 0xA9, 0xE2, 0x82, 0xAC }));
    }

    [Test]
    public void Block_AnyBytes_ReadsBackAsWritten() =>
        WithEdges(Gen.Byte.Array[0, LengthLimit], [], Enumerable.Repeat(byte.MaxValue, LengthLimit).ToArray())
            .Sample(static value =>
            {
                var writer = new ByteWriter(Limit);
                writer.WriteBlock(value);
                var reader = new ByteReader(writer.Written);
                return reader.ReadBlock("value", LengthLimit).SequenceEqual(value) && reader.Remaining == 0;
            });

    [Test]
    public void RawBytes_AnyBytes_ReadBackAsWrittenWithNothingAdded() =>
        WithEdges(Gen.Byte.Array[0, LengthLimit], [], Enumerable.Repeat(byte.MaxValue, LengthLimit).ToArray())
            .Sample(static value =>
            {
                var writer = new ByteWriter(Limit);
                writer.WriteRawBytes(value);
                var reader = new ByteReader(writer.Written);
                return writer.Written.Length == value.Length
                    && reader.ReadRawBytes("value", value.Length).SequenceEqual(value)
                    && reader.Remaining == 0;
            });

    // A count stands in front of its elements, here eight bytes each, and is accepted when all of them are
    // there: none to the most the limit allows.
    [Test]
    public void Count_OfElementsThatAreAllThere_ReadsBackAsWritten() =>
        WithEdges(Gen.Int[0, LengthLimit / sizeof(long)], 0, LengthLimit / sizeof(long))
            .Sample(static count =>
            {
                var writer = new ByteWriter(Limit);
                writer.WriteCount(count);
                writer.WriteRawBytes(new byte[count * sizeof(long)]);
                var reader = new ByteReader(writer.Written);
                return reader.ReadCount("value", limit: LengthLimit / sizeof(long), smallestElementSize: sizeof(long)) == count
                    && reader.Remaining == count * sizeof(long);
            });

    [Test]
    public void NamespacedId_AnyId_ReadsBackAsWritten() =>
        AssertReadsBackAsWritten(
            WithEdges(
                Gen.Select(IdPart, IdPart, static (pack, name) => new NamespacedId($"{pack}:{name}")),
                default,
                new NamespacedId("a:b"),
                new NamespacedId("base:" + new string('z', NamespacedId.MaxLength - "base:".Length))),
            static (writer, value) => writer.WriteNamespacedId(value),
            static (ref reader) => reader.ReadNamespacedId("value"));

    // "No ID" is a value a field can hold, so it has bytes of its own: a length of zero, which no real ID
    // has, and which reads back as no ID.
    [Test]
    public void WriteNamespacedId_OfTheDefault_WritesALengthOfZeroThatReadsBackAsTheDefault()
    {
        var writer = new ByteWriter(Limit);

        writer.WriteNamespacedId(default);

        Assert.Multiple(() =>
        {
            Assert.That(writer.Written.ToArray(), Is.EqualTo(new byte[] { 0, 0, 0, 0 }));
            Assert.That(new ByteReader(writer.Written).ReadNamespacedId("value"), Is.EqualTo(default(NamespacedId)));
        });
    }

    // The format's byte order is its own, not the machine's: the low byte comes first everywhere.
    [Test]
    public void WriteInt32_OfAKnownValue_PutsTheLowByteFirst()
    {
        var writer = new ByteWriter(Limit);

        writer.WriteInt32(0x0102_0304);

        Assert.That(writer.Written.ToArray(), Is.EqualTo(new byte[] { 0x04, 0x03, 0x02, 0x01 }));
    }

    // Left to chance a generator may never draw the values where a width or a sign goes wrong, so they are
    // drawn as often as everything else together.
    private static Gen<T> WithEdges<T>(Gen<T> any, params T[] edges) => Gen.OneOf<T>(Gen.OneOf(edges), any);

    private static void AssertReadsBackAsWritten<T>(Gen<T> values, Action<ByteWriter, T> write, Read<T> read)
        where T : IEquatable<T> =>
        values.Sample(value =>
        {
            var writer = new ByteWriter(Limit);
            write(writer, value);
            var reader = new ByteReader(writer.Written);
            return read(ref reader).Equals(value) && reader.Remaining == 0;
        });
}
