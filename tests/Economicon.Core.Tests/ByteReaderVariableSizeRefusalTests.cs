// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// A text, a block or a list says how long it is before it starts, and whoever wrote the input chose that
// number. It is checked against what the caller allows and against the bytes that are really there before
// anything is done with it, so a few bytes can never ask for gigabytes.
public class ByteReaderVariableSizeRefusalTests
{
    private const int BytesAfterThePrefix = 12;

    public delegate void ReadWithALimit(ref ByteReader reader, int limit);

    [Test]
    public void ReadText_LongerThanTheCallersLimit_IsRefusedNamingTheLengthAndTheLimit()
    {
        byte[] input = [7, 0, 0, 0, 5, 0, 0, 0, (byte)'h', (byte)'e', (byte)'l', (byte)'l', (byte)'o'];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadInt32("Save.Version");
            reader.ReadText("Save.Name", maxBytes: 4);
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.EqualTo(4));
            Assert.That(thrown.What, Is.EqualTo("Save.Name (Text)"));
            Assert.That(
                thrown.Message,
                Is.EqualTo("At byte 4, reading Save.Name (Text): length 5 is over the limit of 4."));
        });
    }

    [Test]
    public void ReadText_ClaimingMoreBytesThanAreLeft_IsRefusedNamingTheBytesNeededAndLeft()
    {
        byte[] input = [100, 0, 0, 0, (byte)'h', (byte)'e', (byte)'l', (byte)'l', (byte)'o'];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadText("Save.Name", maxBytes: 256);
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.Zero);
            Assert.That(
                thrown.Message,
                Is.EqualTo("At byte 0, reading Save.Name (Text): needs 100 bytes after its length, 5 left."));
        });
    }

    // UTF-8 has one byte form for each character and these are not it: a byte that continues nothing, a
    // character spelled with more bytes than it needs (0xC0 0x80 would read as the same zero as 0x00, so two
    // files could hold one text), half of a surrogate pair, a character cut off, a number past the last one
    // Unicode has (RFC 3629, sections 3 and 10).
    [TestCase(new byte[] { 0x80 }, TestName = "{m}(a continuation byte alone)")]
    [TestCase(new byte[] { 0xC0, 0x80 }, TestName = "{m}(zero in two bytes)")]
    [TestCase(new byte[] { 0xE0, 0x80, 0xAF }, TestName = "{m}(a slash in three bytes)")]
    [TestCase(new byte[] { 0xED, 0xA0, 0x80 }, TestName = "{m}(half a surrogate pair)")]
    [TestCase(new byte[] { 0xE2, 0x82 }, TestName = "{m}(a character cut off)")]
    [TestCase(new byte[] { 0xF4, 0x90, 0x80, 0x80 }, TestName = "{m}(past the last character)")]
    [TestCase(new byte[] { 0xFF }, TestName = "{m}(a byte UTF-8 never uses)")]
    public void ReadText_OfBytesThatAreNotUtf8_IsRefused(byte[] text)
    {
        byte[] input = [(byte)text.Length, 0, 0, 0, .. text];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadText("Save.Name", maxBytes: 256);
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.Zero);
            Assert.That(
                thrown.Message,
                Is.EqualTo("At byte 0, reading Save.Name (Text): its bytes are not valid UTF-8."));
        });
    }

    // A limit is the caller's own number, so a wrong one is a bug in the caller and not a bad file.
    [Test]
    public void ReadText_WithANegativeLimit_ThrowsNamingTheLimit()
    {
        Assert.That(
            () =>
            {
                var reader = new ByteReader([0, 0, 0, 0]);
                reader.ReadText("Save.Name", maxBytes: -1);
            },
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("maxBytes"));
    }

    // The defaults are for a caller with no number of its own: a name or a line of text, a block the size of
    // one message, a list of tens of thousands. One step past each is refused like any other limit.
    [Test]
    public void Read_OneStepPastADefaultLimit_IsRefusedNamingThatLimit()
    {
        byte[] textOf4097Bytes = [0x01, 0x10, 0, 0, .. new byte[4097]];
        byte[] blockOf4MiBAndOneByte = [0x01, 0x00, 0x40, 0];
        byte[] countOf65537 = [0x01, 0x00, 0x01, 0];

        Assert.Multiple(() =>
        {
            Assert.That(
                () => new ByteReader(textOf4097Bytes).ReadText("value", ByteLimits.DefaultTextBytes),
                Throws.TypeOf<ByteFormatException>().With.Message.EndWith("length 4097 is over the limit of 4096."));
            Assert.That(
                () => new ByteReader(blockOf4MiBAndOneByte).ReadBlock("value", ByteLimits.DefaultBlockBytes),
                Throws.TypeOf<ByteFormatException>().With.Message.EndWith("length 4194305 is over the limit of 4194304."));
            Assert.That(
                () => new ByteReader(countOf65537).ReadCount("value", ByteLimits.DefaultCount, smallestElementSize: 1),
                Throws.TypeOf<ByteFormatException>().With.Message.EndWith("count 65537 is over the limit of 65536."));
        });
    }

    [Test]
    public void ReadText_OfExactlyTheDefaultLimit_IsAccepted()
    {
        byte[] input = [0x00, 0x10, 0, 0, .. Enumerable.Repeat((byte)'a', 4096)];

        var reader = new ByteReader(input);
        var text = reader.ReadText("value", ByteLimits.DefaultTextBytes);

        Assert.That(text, Has.Length.EqualTo(4096));
    }

    // An ID read from a file obeys the same rule as one written in code, and the refusal says which part of
    // the rule it broke.
    [TestCase(
        "Base:grain",
        "At byte 0, reading Order.Good (NamespacedId): 'Base:grain' is not an ID: 'B' at 0 is not allowed; only "
            + "lowercase ASCII letters, digits, '_', '-' and '.' are.")]
    [TestCase("grain", "At byte 0, reading Order.Good (NamespacedId): 'grain' is not an ID: it has no colon.")]
    [TestCase(
        ":grain",
        "At byte 0, reading Order.Good (NamespacedId): ':grain' is not an ID: its pack, before the colon, is empty.")]
    public void ReadNamespacedId_OfTextTheIdRuleRejects_IsRefusedNamingTheTextAndTheReason(string text, string message)
    {
        byte[] input = [(byte)text.Length, 0, 0, 0, .. text.Select(static c => (byte)c)];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadNamespacedId("Order.Good");
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.Zero);
            Assert.That(thrown.What, Is.EqualTo("Order.Good (NamespacedId)"));
            Assert.That(thrown.Message, Is.EqualTo(message));
        });
    }

    // An ID is ASCII by its rule, so bytes that are not, valid UTF-8 or otherwise, are not an ID.
    [TestCase(new byte[] { (byte)'a', (byte)':', 0xC3, 0xA9 }, TestName = "{m}(a letter with an accent)")]
    [TestCase(new byte[] { (byte)'a', (byte)':', 0xFF }, TestName = "{m}(a byte UTF-8 never uses)")]
    [TestCase(new byte[] { (byte)'a', (byte)':', 0xC1, 0xA2 }, TestName = "{m}(a letter in two bytes)")]
    public void ReadNamespacedId_OfBytesThatAreNotAscii_IsRefused(byte[] text)
    {
        byte[] input = [(byte)text.Length, 0, 0, 0, .. text];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadNamespacedId("Order.Good");
        });

        Assert.That(thrown.Message, Does.StartWith("At byte 0, reading Order.Good (NamespacedId): '").And.Contain("is not an ID"));
    }

    [Test]
    public void ReadNamespacedId_LongerThanAnIdCanBe_IsRefusedNamingTheLengthAndTheLimit()
    {
        byte[] input = [129, 0, 0, 0, .. new byte[129]];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadNamespacedId("Order.Good");
        });

        Assert.That(
            thrown.Message,
            Is.EqualTo("At byte 0, reading Order.Good (NamespacedId): length 129 is over the limit of 128."));
    }

    [Test]
    public void ReadBlock_LongerThanTheCallersLimit_IsRefusedNamingTheLengthAndTheLimit()
    {
        byte[] input = [5, 0, 0, 0, 1, 2, 3, 4, 5];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadBlock("Save.Thumbnail", maxBytes: 4);
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.Zero);
            Assert.That(thrown.What, Is.EqualTo("Save.Thumbnail (Block)"));
            Assert.That(
                thrown.Message,
                Is.EqualTo("At byte 0, reading Save.Thumbnail (Block): length 5 is over the limit of 4."));
        });
    }

    [Test]
    public void ReadBlock_ClaimingMoreBytesThanAreLeft_IsRefusedNamingTheBytesNeededAndLeft()
    {
        byte[] input = [100, 0, 0, 0, 1, 2, 3, 4, 5];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadBlock("Save.Thumbnail", maxBytes: 256);
        });

        Assert.That(
            thrown.Message,
            Is.EqualTo("At byte 0, reading Save.Thumbnail (Block): needs 100 bytes after its length, 5 left."));
    }

    [Test]
    public void ReadBlock_WithANegativeLimit_ThrowsNamingTheLimit()
    {
        Assert.That(
            () =>
            {
                var reader = new ByteReader([0, 0, 0, 0]);
                reader.ReadBlock("Save.Thumbnail", maxBytes: -1);
            },
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("maxBytes"));
    }

    [Test]
    public void ReadRawBytes_OfMoreBytesThanAreLeft_IsRefusedNamingTheBytesNeededAndLeft()
    {
        byte[] input = [9, 1, 2, 3, 4, 5];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadByte("Save.Kind");
            reader.ReadRawBytes("Save.Checksum", length: 32);
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.EqualTo(1));
            Assert.That(
                thrown.Message,
                Is.EqualTo("At byte 1, reading Save.Checksum (RawBytes): needs 32 bytes, 5 left."));
        });
    }

    [Test]
    public void ReadRawBytes_OfANegativeLength_ThrowsNamingTheLength()
    {
        Assert.That(
            () =>
            {
                var reader = new ByteReader([1, 2, 3]);
                reader.ReadRawBytes("Save.Checksum", length: -1);
            },
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("length"));
    }

    [Test]
    public void ReadCount_AboveTheCallersLimit_IsRefusedNamingTheCountAndTheLimit()
    {
        byte[] input = [5, 0, 0, 0, 1, 2, 3, 4, 5];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadCount("Market.Orders", limit: 4, smallestElementSize: 1);
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.Zero);
            Assert.That(thrown.What, Is.EqualTo("Market.Orders (Count)"));
            Assert.That(
                thrown.Message,
                Is.EqualTo("At byte 0, reading Market.Orders (Count): count 5 is over the limit of 4."));
        });
    }

    // Three orders of at least eight bytes cannot be in sixteen bytes, whatever the bytes say: the count is
    // turned away before a list is made for it.
    [Test]
    public void ReadCount_OfMoreElementsThanTheBytesLeftCanHold_IsRefusedNamingTheBytesNeededAndLeft()
    {
        byte[] input = [3, 0, 0, 0, .. new byte[16]];

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadCount("Market.Orders", limit: 1_000, smallestElementSize: 8);
        });

        Assert.That(
            thrown.Message,
            Is.EqualTo("At byte 0, reading Market.Orders (Count): 3 elements need at least 24 bytes, 16 left."));
    }

    [Test]
    public void ReadCount_OfExactlyTheElementsTheBytesLeftCanHold_IsAccepted()
    {
        byte[] input = [2, 0, 0, 0, .. new byte[16]];

        var reader = new ByteReader(input);
        var count = reader.ReadCount("Market.Orders", limit: 2, smallestElementSize: 8);

        Assert.That(count, Is.EqualTo(2));
    }

    // An element of no bytes would let a count of any size fit in no input at all, so the bytes left could
    // bound nothing.
    [TestCase(-1, 1, "limit")]
    [TestCase(10, 0, "smallestElementSize")]
    [TestCase(10, -1, "smallestElementSize")]
    public void ReadCount_WithALimitOrElementSizeThatBoundsNothing_ThrowsNamingIt(
        int limit, int smallestElementSize, string argument)
    {
        Assert.That(
            () =>
            {
                var reader = new ByteReader([0, 0, 0, 0]);
                reader.ReadCount("Market.Orders", limit, smallestElementSize);
            },
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo(argument));
    }

    // The largest numbers a prefix can hold are where a careless check goes wrong: added to a position they
    // wrap around to a small number that passes, and turned into a signed number they go negative. Each must
    // be refused as the number it is, by the format's own exception and not by an arithmetic overflow.
    [TestCaseSource(nameof(PrefixesAroundTheLargestForEveryKindAndLimit))]
    public void Read_WithALengthOrCountAroundTheLargestItsPrefixHolds_IsRefusedNamingThatNumber(
        ReadWithALimit read, uint prefix, int limit)
    {
        var input = new byte[sizeof(uint) + BytesAfterThePrefix];
        BinaryPrimitives.WriteUInt32LittleEndian(input, prefix);

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            read(ref reader, limit);
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.Offset, Is.Zero);
            Assert.That(thrown.Message, Does.Contain(FormattableString.Invariant($" {prefix} ")));
        });
    }

    [TestCase((uint)int.MaxValue, "At byte 0, reading Save.Name (Text): needs 2147483647 bytes after its length, 12 left.")]
    [TestCase(uint.MaxValue, "At byte 0, reading Save.Name (Text): length 4294967295 is over the limit of 2147483647.")]
    public void ReadText_UnderTheWidestLimitWithTheLargestLengths_IsRefusedForTheRightReason(
        uint prefix, string message)
    {
        var input = new byte[sizeof(uint) + BytesAfterThePrefix];
        BinaryPrimitives.WriteUInt32LittleEndian(input, prefix);

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadText("Save.Name", maxBytes: int.MaxValue);
        });

        Assert.That(thrown.Message, Is.EqualTo(message));
    }

    // The largest count of the largest elements: the bytes they would need are more than a 32-bit number
    // holds, and the message still says how many.
    [Test]
    public void ReadCount_OfTheMostElementsOfTheLargestSize_IsRefusedNamingTheBytesTheyWouldNeed()
    {
        var input = new byte[sizeof(uint) + BytesAfterThePrefix];
        BinaryPrimitives.WriteUInt32LittleEndian(input, int.MaxValue);

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(input);
            reader.ReadCount("Market.Orders", limit: int.MaxValue, smallestElementSize: int.MaxValue);
        });

        Assert.That(
            thrown.Message,
            Is.EqualTo(
                "At byte 0, reading Market.Orders (Count): 2147483647 elements need at least "
                + "4611686014132420609 bytes, 12 left."));
    }

    private static IEnumerable<TestCaseData> PrefixesAroundTheLargestForEveryKindAndLimit()
    {
        (string Name, ReadWithALimit Read)[] kinds =
        [
            ("Text", static (ref reader, limit) => reader.ReadText("value", limit)),
            ("Block", static (ref reader, limit) => reader.ReadBlock("value", limit)),
            ("Count of 1-byte elements", static (ref reader, limit) => reader.ReadCount("value", limit, 1)),
            ("Count of 8-byte elements", static (ref reader, limit) => reader.ReadCount("value", limit, sizeof(long))),
            ("Count of 2 GB elements", static (ref reader, limit) => reader.ReadCount("value", limit, int.MaxValue)),
        ];
        uint[] prefixes = [int.MaxValue - 1u, int.MaxValue, int.MaxValue + 1u, uint.MaxValue - 1, uint.MaxValue];
        int[] limits = [256, int.MaxValue];

        return
            from kind in kinds
            from prefix in prefixes
            from limit in limits
            select new TestCaseData(kind.Read, prefix, limit)
                .SetArgDisplayNames(kind.Name, FormattableString.Invariant($"prefix {prefix}"), FormattableString.Invariant($"limit {limit}"));
    }
}
