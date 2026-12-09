// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

// The writer's buffer grows as it is written to, and the caller says how far: a save, a replay or a packet
// each has its own largest size, and going past it is refused where it happens, not found out later.
public class ByteWriterTests
{
    [Test]
    public void Write_PastTheLimit_IsRefusedNamingWhereWhatAndTheLimit()
    {
        var writer = new ByteWriter(limit: 10);
        writer.WriteInt64(1);

        var thrown = Assert.Throws<ByteFormatException>(() => writer.WriteInt32(2));

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.EqualTo(8));
            Assert.That(thrown.What, Is.EqualTo("Int32"));
            Assert.That(thrown.Message, Is.EqualTo("At byte 8, writing Int32: needs 4 bytes, the limit is 10."));
        });
    }

    [Test]
    public void Write_ThatWasRefused_LeavesWhatWasWrittenBeforeIt()
    {
        var writer = new ByteWriter(limit: 10);
        writer.WriteInt64(1);

        Assert.That(() => writer.WriteInt32(2), Throws.TypeOf<ByteFormatException>());

        Assert.That(writer.Written.ToArray(), Is.EqualTo(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 }));
    }

    [Test]
    public void Write_UpToTheLimitExactly_IsAccepted()
    {
        var writer = new ByteWriter(limit: 12);
        writer.WriteInt64(1);

        writer.WriteInt32(2);

        Assert.That(writer.Written.Length, Is.EqualTo(12));
    }

    [Test]
    public void Write_UnderALimitOfNothing_IsRefused()
    {
        var writer = new ByteWriter(limit: 0);

        var thrown = Assert.Throws<ByteFormatException>(() => writer.WriteBool(true));

        Assert.That(thrown.Message, Is.EqualTo("At byte 0, writing Bool: needs 1 byte, the limit is 0."));
    }

    // 8,000 bytes from an empty writer: the buffer has to grow several times on the way, and every byte
    // written before each growth has to come along.
    [Test]
    public void Write_OfMoreThanTheBufferHeldAtFirst_KeepsEveryByteInOrder()
    {
        const int Values = 1_000;
        var writer = new ByteWriter(limit: 10_000);

        for (var value = 0; value < Values; value++)
        {
            writer.WriteInt64(value);
        }

        Assert.That(ReadInt64s(writer.Written, Values), Is.EqualTo(Enumerable.Range(0, Values)));
    }

    // A limit that is not a power of two: doubling would step over it, so the last growth has to stop at the
    // limit exactly, neither short of it nor past it.
    [Test]
    public void Write_UnderALimitTheBufferCannotDoubleTo_FillsUpToTheLimitAndIsRefusedPastIt()
    {
        const int Limit = 300;
        const int ValuesThatFit = Limit / sizeof(long);
        var writer = new ByteWriter(Limit);
        for (var value = 0; value < ValuesThatFit; value++)
        {
            writer.WriteInt64(value);
        }

        var thrown = Assert.Throws<ByteFormatException>(() => writer.WriteInt64(ValuesThatFit));

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Message, Is.EqualTo("At byte 296, writing Int64: needs 8 bytes, the limit is 300."));
            Assert.That(ReadInt64s(writer.Written, ValuesThatFit), Is.EqualTo(Enumerable.Range(0, ValuesThatFit)));
        });
    }

    [Test]
    public void Clear_AfterWrites_LeavesNothingWrittenAndTheNextWriteAtTheStart()
    {
        var writer = new ByteWriter(limit: 16);
        writer.WriteInt64(1);

        writer.Clear();
        writer.WriteByte(7);

        Assert.That(writer.Written.ToArray(), Is.EqualTo(new byte[] { 7 }));
    }

    // An array cannot be longer than Array.MaxLength, so a larger limit could only end in the runtime's
    // out-of-memory error where the writer's own refusal was promised.
    [TestCase(-1)]
    [TestCase(int.MaxValue)]
    public void Constructor_WithALimitNoBufferCanHave_ThrowsNamingTheLimit(int limit)
    {
        Assert.That(
            () => new ByteWriter(limit),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("limit"));
    }

    private static List<long> ReadInt64s(ReadOnlySpan<byte> bytes, int count)
    {
        var reader = new ByteReader(bytes);
        var values = new List<long>(count);
        for (var index = 0; index < count; index++)
        {
            values.Add(reader.ReadInt64("value"));
        }

        reader.ExpectEnd();
        return values;
    }
}
