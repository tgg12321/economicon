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

    // A text that does not fit leaves no length behind either: a length with no text after it would make
    // everything written next read as that text.
    [Test]
    public void WriteText_PastTheLimit_IsRefusedAndLeavesNothingOfTheText()
    {
        var writer = new ByteWriter(limit: 8);

        var thrown = Assert.Throws<ByteFormatException>(() => writer.WriteText("hello"));

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Message, Is.EqualTo("At byte 0, writing Text: needs 9 bytes, the limit is 8."));
            Assert.That(writer.Written.Length, Is.Zero);
        });
    }

    // Half of a surrogate pair is not a character, so UTF-8 has no bytes for it. Writing a stand-in would
    // save a different text from the one in memory without a word.
    // The halves are passed as characters: an attribute's text is stored as UTF-8, which has no way to hold
    // one, so a text argument would arrive with the half already replaced.
    [TestCase('\uD83D', TestName = "{m}(a first half alone)")]
    [TestCase('\uDE00', TestName = "{m}(a second half alone)")]
    public void WriteText_OfTextThatIsNotUnicode_ThrowsAndLeavesNothingWritten(char half)
    {
        var value = $"a{half}b";
        var writer = new ByteWriter(limit: 64);

        Assert.Multiple(() =>
        {
            Assert.That(
                () => writer.WriteText(value),
                Throws.ArgumentException.With.Property("ParamName").EqualTo("value"));
            Assert.That(writer.Written.Length, Is.Zero);
        });
    }

    [Test]
    public void WriteNamespacedId_PastTheLimit_IsRefusedAndLeavesNothingOfTheId()
    {
        var writer = new ByteWriter(limit: 8);

        var thrown = Assert.Throws<ByteFormatException>(() => writer.WriteNamespacedId(new NamespacedId("base:grain")));

        Assert.Multiple(() =>
        {
            Assert.That(
                thrown.Message,
                Is.EqualTo("At byte 0, writing NamespacedId: needs 14 bytes, the limit is 8."));
            Assert.That(writer.Written.Length, Is.Zero);
        });
    }

    [Test]
    public void WriteBlock_PastTheLimit_IsRefusedAndLeavesNothingOfTheBlock()
    {
        var writer = new ByteWriter(limit: 8);

        var thrown = Assert.Throws<ByteFormatException>(() => writer.WriteBlock([1, 2, 3, 4, 5]));

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Message, Is.EqualTo("At byte 0, writing Block: needs 9 bytes, the limit is 8."));
            Assert.That(writer.Written.Length, Is.Zero);
        });
    }

    [Test]
    public void WriteRawBytes_PastTheLimit_IsRefusedNamingTheBytesNeeded()
    {
        var writer = new ByteWriter(limit: 4);

        var thrown = Assert.Throws<ByteFormatException>(() => writer.WriteRawBytes([1, 2, 3, 4, 5]));

        Assert.That(thrown.Message, Is.EqualTo("At byte 0, writing RawBytes: needs 5 bytes, the limit is 4."));
    }

    [Test]
    public void WriteCount_OfLessThanNothing_ThrowsNamingTheCount()
    {
        var writer = new ByteWriter(limit: 8);

        Assert.That(
            () => writer.WriteCount(-1),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("count"));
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
