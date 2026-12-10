// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

// The reader's input is whatever someone sent or saved. Bytes that are not the format must be turned away
// with the one exception a loader catches, and its message must say where and why, because nobody can step
// through a save file a player posted.
public class ByteReaderRefusalTests
{
    [TestCaseSource(typeof(FixedSizeKind), nameof(FixedSizeKind.All))]
    public void Read_InputOneByteShortOfTheValue_IsRefusedNamingWhatWasReadAndTheBytesNeededAndLeft(
        FixedSizeKind kind)
    {
        var input = new byte[kind.Size - 1];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            kind.Copy(ref reader, "Order.Field", new ByteWriter(kind.Size));
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.Zero);
            Assert.That(thrown.What, Is.EqualTo($"Order.Field ({kind.Name})"));
            Assert.That(
                thrown.Message,
                Does.StartWith($"At byte 0, reading Order.Field ({kind.Name}): needs {kind.Size} byte")
                    .And.EndWith($", {kind.Size - 1} left."));
        });
    }

    // The offset is where the value that could not be read starts, not where the input ends.
    [Test]
    public void Read_InputCutInsideALaterValue_IsRefusedAtTheByteThatValueStartsAt()
    {
        var input = new byte[sizeof(int) + 3];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadInt32("Order.Quantity");
            reader.ReadInt64("Order.Tick");
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.EqualTo(4));
            Assert.That(thrown.Message, Is.EqualTo("At byte 4, reading Order.Tick (Int64): needs 8 bytes, 3 left."));
        });
    }

    [Test]
    public void Read_OfAOneByteValueFromNoInput_IsRefusedAskingForOneByte()
    {
        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader([]);
            reader.ReadByte("Order.Kind");
        });

        Assert.That(thrown.Message, Is.EqualTo("At byte 0, reading Order.Kind (Byte): needs 1 byte, 0 left."));
    }

    // A bool has two byte forms and no more: if 2 read as true, two different files would hold the same
    // value, and a hash of the bytes would no longer be a hash of the state.
    [TestCase(2)]
    [TestCase(0x80)]
    [TestCase(0xFF)]
    public void ReadBool_OfAByteThatIsNeither0Nor1_IsRefusedNamingTheByteFound(byte found)
    {
        byte[] input = [1, found];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadBool("Order.IsOpen");
            reader.ReadBool("Order.IsBuy");
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.EqualTo(1));
            Assert.That(thrown.What, Is.EqualTo("Order.IsBuy (Bool)"));
            Assert.That(
                thrown.Message,
                Is.EqualTo($"At byte 1, reading Order.IsBuy (Bool): a bool byte must be 0 or 1, found {found}."));
        });
    }

    // No allocator hands out a negative slot, so no writer writes one: bytes that claim it are not an ID.
    [TestCase(-1, new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 1, 0, 0, 0 })]
    [TestCase(int.MinValue, new byte[] { 0, 0, 0, 0x80, 1, 0, 0, 0 })]
    public void ReadEntityId_WithANegativeSlot_IsRefusedNamingTheSlotFound(int slot, byte[] input)
    {
        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadEntityId("Order.Buyer");
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.Zero);
            Assert.That(
                thrown.Message,
                Is.EqualTo(
                    FormattableString.Invariant(
                        $"At byte 0, reading Order.Buyer (EntityId): a slot cannot be negative, found {slot}.")));
        });
    }

    [Test]
    public void ExpectEnd_WithBytesLeftOver_IsRefusedNamingWhereTheyStartAndHowMany()
    {
        var input = new byte[sizeof(int) + 3];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadInt32("Order.Quantity");
            reader.ExpectEnd();
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.EqualTo(4));
            Assert.That(thrown.What, Is.EqualTo("the end of input"));
            Assert.That(thrown.Message, Is.EqualTo("At byte 4, expecting the end of input: 3 bytes left."));
        });
    }

    [Test]
    public void ExpectEnd_WithEveryByteRead_Passes()
    {
        var input = new byte[sizeof(int)];

        Assert.That(
            () =>
            {
                var reader = new ByteReader(input);
                reader.ReadInt32("Order.Quantity");
                reader.ExpectEnd();
            },
            Throws.Nothing);
    }
}
