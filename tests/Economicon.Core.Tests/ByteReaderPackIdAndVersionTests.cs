// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

// Wherever a run says which packs it read - a session's start claim, a replay's head - it names each by its
// pack ID and three version numbers. Both are read here, so bytes anyone may have written are refused the
// same way and by the reader, not by whatever the pack or version type would throw at them.
public class ByteReaderPackIdAndVersionTests
{
    private const int MostOfAVersionPart = 999_999_999;

    [Test]
    public void ReadPackId_APackIdAsItWasWritten_ReadsItBack()
    {
        var writer = new ByteWriter(64);
        writer.WriteText("sample");

        var reader = new ByteReader(writer.Written);

        Assert.That(reader.ReadPackId("pack"), Is.EqualTo("sample"));
    }

    [TestCase("Sample", TestName = "a capital letter")]
    [TestCase("sample:widget", TestName = "a whole namespaced ID")]
    [TestCase("", TestName = "nothing at all")]
    public void ReadPackId_TextThatIsNotAPackId_IsRefusedNamingTheTextAndTheRule(string text)
    {
        var writer = new ByteWriter(64);
        writer.WriteText(text);
        var written = writer.Written.ToArray();

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(written);
            reader.ReadPackId("pack");
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.What, Is.EqualTo("pack (Text)"));
            Assert.That(thrown.Offset, Is.Zero);
            Assert.That(thrown.Message, Does.StartWith($"At byte 0, reading pack (Text): '{text}' is not a pack ID: "));
        });
    }

    [TestCase(0)]
    [TestCase(MostOfAVersionPart)]
    public void ReadVersionPart_APartWithinWhatAVersionHolds_ReadsItBack(int part)
    {
        var writer = new ByteWriter(64);
        writer.WriteInt32(part);

        var reader = new ByteReader(writer.Written);

        Assert.That(reader.ReadVersionPart("pack version major", MostOfAVersionPart), Is.EqualTo(part));
    }

    [TestCase(-1, TestName = "below zero")]
    [TestCase(MostOfAVersionPart + 1, TestName = "over what a version holds")]
    public void ReadVersionPart_APartOutsideWhatAVersionHolds_IsRefusedNamingTheRangeAndThePart(int part)
    {
        var writer = new ByteWriter(64);
        writer.WriteInt32(7);
        writer.WriteInt32(part);
        var written = writer.Written.ToArray();

        var thrown = Assert.Throws<ByteFormatException>(() =>
        {
            var reader = new ByteReader(written);
            reader.ReadInt32("pack count");
            reader.ReadVersionPart("pack version major", MostOfAVersionPart);
        });

        Assert.Multiple(() =>
        {
            Assert.That(thrown.What, Is.EqualTo("pack version major (Int32)"));
            Assert.That(thrown.Offset, Is.EqualTo(sizeof(int)));
            Assert.That(
                thrown.Message,
                Is.EqualTo(
                    $"At byte 4, reading pack version major (Int32): a version part is from 0 to "
                    + $"{MostOfAVersionPart}, found {part}."));
        });
    }
}
