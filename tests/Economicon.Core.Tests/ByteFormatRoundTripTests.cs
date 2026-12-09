// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Whatever is written must read back as the same value, for every value a kind can hold and not only the
// ones someone thought of: saves, replays and orders from other players all go through these few methods.
public class ByteFormatRoundTripTests
{
    private const int Limit = 64;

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
