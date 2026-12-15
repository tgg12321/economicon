// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class PngEncoderErrorTests
{
    [TestCase(0, 2, "at least one pixel wide", TestName = "Write_AZeroWidth_SaysAnImageIsAtLeastOnePixelWide")]
    [TestCase(-1, 2, "at least one pixel wide", TestName = "Write_ANegativeWidth_SaysAnImageIsAtLeastOnePixelWide")]
    [TestCase(2, 0, "at least one pixel tall", TestName = "Write_AZeroHeight_SaysAnImageIsAtLeastOnePixelTall")]
    [TestCase(2, -1, "at least one pixel tall", TestName = "Write_ANegativeHeight_SaysAnImageIsAtLeastOnePixelTall")]
    public void Write_ADimensionBelowOne_ThrowsNamingTheReason(int width, int height, string reason)
    {
        using var stream = new MemoryStream();

        Assert.That(
            () => new PngEncoder().Write(stream, width, height, []),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains(reason));
    }

    [Test]
    public void Write_MorePixelsThanTheLimit_ThrowsNamingTheCountAndTheLimit()
    {
        using var stream = new MemoryStream();

        Assert.That(
            () => new PngEncoder().Write(stream, width: 4097, height: 4096, []),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                .Contains("holds 16781312 pixels; this encoder writes at most 16777216"));
    }

    [TestCase(17, TestName = "Write_PixelsOneByteShort_ThrowsNamingBothLengths")]
    [TestCase(19, TestName = "Write_PixelsOneByteLong_ThrowsNamingBothLengths")]
    [TestCase(0, TestName = "Write_NoPixelsAtAll_ThrowsNamingBothLengths")]
    public void Write_PixelsOfTheWrongLength_ThrowsNamingBothLengths(int given)
    {
        using var stream = new MemoryStream();

        Assert.That(
            () => new PngEncoder().Write(stream, width: 3, height: 2, new byte[given]),
            Throws.ArgumentException.With.Message
                .Contains($"needs 18 bytes, three for each pixel; {given} were given"));
    }

    [TestCase(23, TestName = "WriteRgba_PixelsOneByteShort_ThrowsNamingBothLengths")]
    [TestCase(25, TestName = "WriteRgba_PixelsOneByteLong_ThrowsNamingBothLengths")]
    [TestCase(18, TestName = "WriteRgba_PixelsWithoutRoomForAlpha_ThrowsNamingBothLengths")]
    public void WriteRgba_PixelsOfTheWrongLength_ThrowsNamingBothLengths(int given)
    {
        using var stream = new MemoryStream();

        Assert.That(
            () => new PngEncoder().WriteRgba(stream, width: 3, height: 2, new byte[given]),
            Throws.ArgumentException.With.Message
                .Contains($"needs 24 bytes, four for each pixel; {given} were given"));
    }

    [Test]
    public void WriteRgba_MorePixelsThanTheLimit_ThrowsNamingTheCountAndTheLimit()
    {
        using var stream = new MemoryStream();

        Assert.That(
            () => new PngEncoder().WriteRgba(stream, width: 4097, height: 4096, []),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                .Contains("holds 16781312 pixels; this encoder writes at most 16777216"));
    }

    [Test]
    public void WriteRgba_AZeroWidth_SaysAnImageIsAtLeastOnePixelWide()
    {
        using var stream = new MemoryStream();

        Assert.That(
            () => new PngEncoder().WriteRgba(stream, width: 0, height: 2, []),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("at least one pixel wide"));
    }
}
