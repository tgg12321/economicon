// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class PngEncoderTests
{
    [Test]
    public void Write_AnImage_StartsWithTheSignatureAndHoldsIhdrThenIdatThenIend()
    {
        using var stream = new MemoryStream();

        new PngEncoder().Write(stream, width: 3, height: 2, Ramp(3 * 2 * 3));

        Assert.That(
            stream.ToArray()[..8],
            Is.EqualTo(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }));
        Assert.That(Read(stream).ChunkOrder, Is.EqualTo("IHDR,IDAT,IEND"));
    }

    [Test]
    public void Write_AnImage_DeclaresItsSizeAsEightBitTruecolourWithNoInterlacing()
    {
        var png = Written(width: 3, height: 2);

        Assert.That(png.Width, Is.EqualTo(3));
        Assert.That(png.Height, Is.EqualTo(2));
        Assert.That(png.BitDepth, Is.EqualTo(8));
        Assert.That(png.ColourType, Is.EqualTo(2));
        Assert.That(png.CompressionMethod, Is.EqualTo(0));
        Assert.That(png.FilterMethod, Is.EqualTo(0));
        Assert.That(png.Interlace, Is.EqualTo(0));
    }

    [Test]
    public void Write_AnImage_EndsWithTheIendChunkAndItsPublishedCrc() =>
        // The last twelve bytes of every PNG: a zero length, the type, and the CRC goal.md names.
        Assert.That(
            Bytes(width: 3, height: 2)[^12..],
            Is.EqualTo(new byte[] { 0, 0, 0, 0, (byte)'I', (byte)'E', (byte)'N', (byte)'D', 0xAE, 0x42, 0x60, 0x82 }));

    [Test]
    public void Write_AnImage_FiltersEveryRowWithSub() =>
        Assert.That(Written(width: 3, height: 2).RowFilters, Is.EqualTo(new byte[] { 1, 1 }));

    [TestCase(1, 1, TestName = "Write_OnePixel_RoundTripsIt")]
    [TestCase(3, 2, TestName = "Write_ThreeByTwo_RoundTripsEveryPixelInRowOrder")]
    [TestCase(5, 3, TestName = "Write_ARowOfFifteenBytes_RoundTripsEveryPixel")]
    [TestCase(1, 7, TestName = "Write_OnePixelWide_RoundTripsEveryPixel")]
    [TestCase(7, 1, TestName = "Write_OnePixelTall_RoundTripsEveryPixel")]
    public void Write_AnImage_RoundTripsEveryPixel(int width, int height)
    {
        var pixels = Ramp(width * height * 3);

        var png = Written(width, height, pixels);

        Assert.That(png.Pixels, Is.EqualTo(pixels));
    }

    // 2,048 x 2,048 is the size the engine's own benchmark draws, and the one case where the row buffer and
    // the IDAT chunking are large enough for an off-by-one in either to show. Compressing and inflating 12.6
    // MB takes about 0.15 s on the owner's PC but 1.1 to 1.5 s on CI's shared runners, over the fast tier's
    // one second, so it lives in the slow tier and runs in the full check and on CI.
    [Test]
    [Category("Slow")]
    public void Write_TwoThousandAndFortyEightSquare_RoundTripsEveryPixel()
    {
        var pixels = Ramp(2048 * 2048 * 3);

        var png = Written(width: 2048, height: 2048, pixels);

        // Twelve million bytes compared one NUnit element at a time take over a second, which would put this
        // test out of the fast tier; the span comparison is the same check, and names where it first differs.
        Assert.That(FirstDifference(png.Pixels, pixels), Is.EqualTo(-1));
    }

    // The staging buffer holds 64 KiB, and compressible pixels never fill it: these do not compress, so the
    // deflated data runs past one chunk and the splitting in IdatChunkStream is what is under test.
    [Test]
    public void Write_PixelsThatDoNotCompress_SplitsThemOverConsecutiveIdatChunks()
    {
        var pixels = Noise(200 * 200 * 3);

        var png = Written(width: 200, height: 200, pixels);

        Assert.That(png.ChunkOrder, Is.EqualTo("IHDR,IDAT,IDAT,IEND"));
        Assert.That(png.Pixels, Is.EqualTo(pixels));
    }

    [Test]
    public void Write_ASmallerImageAfterALargerOne_RoundTripsEveryPixelOfTheSmaller()
    {
        var encoder = new PngEncoder();
        var large = Ramp(8 * 8 * 3);
        var small = Ramp(2 * 2 * 3);
        _ = Written(width: 8, height: 8, large, encoder);

        var png = Written(width: 2, height: 2, small, encoder);

        Assert.That(png.Pixels, Is.EqualTo(small));
    }

    [Test]
    public void Write_AnImage_LeavesTheStreamOpenAndPositionedAfterTheLastByteItWrote()
    {
        using var stream = new WatchedStream();
        stream.Write([0x2A]);

        new PngEncoder().Write(stream, width: 3, height: 2, Ramp(3 * 2 * 3));

        Assert.That(stream.Closed, Is.False);
        Assert.That(stream.Position, Is.EqualTo(stream.Length));
        Assert.That(PngFile.Read(stream.ToArray().AsSpan(1)).Height, Is.EqualTo(2));
    }

    [Test]
    public void WriteRgba_AnImage_DeclaresItsSizeAsEightBitTruecolourWithAlphaAndNoInterlacing()
    {
        var png = WrittenRgba(width: 3, height: 2);

        Assert.That(png.Width, Is.EqualTo(3));
        Assert.That(png.Height, Is.EqualTo(2));
        Assert.That(png.BitDepth, Is.EqualTo(8));
        Assert.That(png.ColourType, Is.EqualTo(6));
        Assert.That(png.CompressionMethod, Is.EqualTo(0));
        Assert.That(png.FilterMethod, Is.EqualTo(0));
        Assert.That(png.Interlace, Is.EqualTo(0));
    }

    [Test]
    public void WriteRgba_AnImage_FiltersEveryRowWithSub() =>
        Assert.That(WrittenRgba(width: 3, height: 2).RowFilters, Is.EqualTo(new byte[] { 1, 1 }));

    [TestCase(1, 1, TestName = "WriteRgba_OnePixel_RoundTripsIt")]
    [TestCase(3, 2, TestName = "WriteRgba_ThreeByTwo_RoundTripsEveryPixelInRowOrder")]
    [TestCase(5, 3, TestName = "WriteRgba_ARowOfTwentyBytes_RoundTripsEveryPixel")]
    [TestCase(1, 7, TestName = "WriteRgba_OnePixelWide_RoundTripsEveryPixel")]
    [TestCase(7, 1, TestName = "WriteRgba_OnePixelTall_RoundTripsEveryPixel")]
    public void WriteRgba_AnImage_RoundTripsEveryPixel(int width, int height)
    {
        var pixels = Ramp(width * height * 4);

        var png = WrittenRgba(width, height, pixels);

        Assert.That(png.Pixels, Is.EqualTo(pixels));
    }

    // A readback of a target drawn with transparency carries alpha that is neither 0 nor 255; if the encoder
    // dropped or saturated the fourth channel, the picture would no longer be the pixels the target held.
    [Test]
    public void WriteRgba_PixelsWithEveryKindOfAlpha_RoundTripsTheAlphaChannel()
    {
        byte[] pixels =
        [
            10, 20, 30, 0,
            40, 50, 60, 1,
            70, 80, 90, 128,
            100, 110, 120, 254,
            130, 140, 150, 255,
            160, 170, 180, 77,
        ];

        var png = WrittenRgba(width: 3, height: 2, pixels);

        Assert.That(png.Pixels, Is.EqualTo(pixels));
    }

    // The two methods share the encoder's row buffer, and a row of four-byte pixels is wider than a row of
    // three-byte ones at the same width: a buffer sized for the first write must not be reused for the second.
    [Test]
    public void WriteRgba_AfterAnImageWithNoAlphaOfTheSameSize_RoundTripsEveryPixel()
    {
        var encoder = new PngEncoder();
        var pixels = Ramp(4 * 4 * 4);
        _ = Written(width: 4, height: 4, Ramp(4 * 4 * 3), encoder);

        var png = WrittenRgba(width: 4, height: 4, pixels, encoder);

        Assert.That(png.Pixels, Is.EqualTo(pixels));
    }

    [Test]
    public void Write_AfterAnImageWithAlphaOfTheSameSize_RoundTripsEveryPixel()
    {
        var encoder = new PngEncoder();
        var pixels = Ramp(4 * 4 * 3);
        _ = WrittenRgba(width: 4, height: 4, Ramp(4 * 4 * 4), encoder);

        var png = Written(width: 4, height: 4, pixels, encoder);

        Assert.That(png.Pixels, Is.EqualTo(pixels));
    }

    /// <summary>Where two pixel buffers first differ, or -1 when they do not.</summary>
    private static int FirstDifference(byte[] read, byte[] written)
    {
        if (read.Length != written.Length)
        {
            return read.Length < written.Length ? read.Length : written.Length;
        }

        return read.AsSpan().SequenceEqual(written) ? -1 : read.AsSpan().CommonPrefixLength(written);
    }

    private static PngFile Written(int width, int height, byte[]? pixels = null, PngEncoder? encoder = null)
    {
        using var stream = new MemoryStream();
        (encoder ?? new PngEncoder()).Write(stream, width, height, pixels ?? Ramp(width * height * 3));
        return Read(stream);
    }

    private static PngFile WrittenRgba(int width, int height, byte[]? pixels = null, PngEncoder? encoder = null)
    {
        using var stream = new MemoryStream();
        (encoder ?? new PngEncoder()).WriteRgba(stream, width, height, pixels ?? Ramp(width * height * 4));
        return Read(stream);
    }

    private static byte[] Bytes(int width, int height)
    {
        using var stream = new MemoryStream();
        new PngEncoder().Write(stream, width, height, Ramp(width * height * 3));
        return stream.ToArray();
    }

    private static PngFile Read(MemoryStream stream) => PngFile.Read(stream.ToArray());

    /// <summary>Bytes 0, 1, 2, ... so every pixel differs from its neighbours and from the row above.</summary>
    private static byte[] Ramp(int length)
    {
        var bytes = new byte[length];
        for (var i = 0; i < length; i++)
        {
            bytes[i] = (byte)(i * 7);
        }

        return bytes;
    }

    /// <summary>Bytes a deflater cannot shrink: one xorshift sequence, the same on every machine.</summary>
    private static byte[] Noise(int length)
    {
        var bytes = new byte[length];
        var state = 0x2545F4914F6CDD1Dul;
        for (var i = 0; i < length; i++)
        {
            state ^= state << 13;
            state ^= state >> 7;
            state ^= state << 17;
            bytes[i] = (byte)state;
        }

        return bytes;
    }

    private sealed class WatchedStream : MemoryStream
    {
        internal bool Closed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Closed = true;
            base.Dispose(disposing);
        }
    }
}
