// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

[TestFixture]
internal sealed class PngDecoderTests
{
    [Test]
    public void Read_TruecolourWithAlpha_GivesTheSizeAndThePixels()
    {
        var png = Image(8, 4, PngBytes.TruecolourWithAlpha);

        var image = new PngDecoder().Read(new MemoryStream(png.Build()), "memory.png");

        Assert.That(image.Width, Is.EqualTo(8));
        Assert.That(image.Height, Is.EqualTo(4));
        Assert.That(image.Pixels.ToArray(), Is.EqualTo(png.ExpectedRgba()));
    }

    [TestCase((byte)0, TestName = "Read_RowFilterNone_ReconstructsThePixels")]
    [TestCase((byte)1, TestName = "Read_RowFilterSub_ReconstructsThePixels")]
    [TestCase((byte)2, TestName = "Read_RowFilterUp_ReconstructsThePixels")]
    [TestCase((byte)3, TestName = "Read_RowFilterAverage_ReconstructsThePixels")]
    [TestCase((byte)4, TestName = "Read_RowFilterPaeth_ReconstructsThePixels")]
    public void Read_OneRowFilterThroughout_ReconstructsThePixels(byte filter)
    {
        var png = Image(9, 6, PngBytes.TruecolourWithAlpha) with { RowFilters = [filter] };

        var image = new PngDecoder().Read(new MemoryStream(png.Build()), "memory.png");

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(png.ExpectedRgba()));
    }

    [Test]
    public void Read_AllFiveRowFiltersInOneImage_ReconstructsThePixels()
    {
        var png = Image(9, 10, PngBytes.TruecolourWithAlpha) with { RowFilters = [0, 1, 2, 3, 4] };

        var image = new PngDecoder().Read(new MemoryStream(png.Build()), "memory.png");

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(png.ExpectedRgba()));
    }

    [Test]
    public void Read_Truecolour_GivesEveryPixelAlpha255()
    {
        var png = Image(5, 3, PngBytes.Truecolour) with { RowFilters = [4] };

        var image = new PngDecoder().Read(new MemoryStream(png.Build()), "memory.png");

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(png.ExpectedRgba()));
    }

    /// <summary>
    /// A picture whose bytes vary in every direction, so a filter read against the wrong neighbour, the wrong
    /// channel or the wrong row cannot reconstruct it by luck.
    /// </summary>
    private static PngBytes Image(int width, int height, byte colourType)
    {
        var channels = colourType == PngBytes.Truecolour ? 3 : 4;
        var pixels = new byte[width * height * channels];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var pixel = ((y * width) + x) * channels;
                pixels[pixel] = (byte)((x * 37) + (y * 11));
                pixels[pixel + 1] = (byte)(200 - (x * 13) + y);
                pixels[pixel + 2] = (byte)((x * x) + (y * y * 7));
                if (channels == 4)
                {
                    pixels[pixel + 3] = (byte)(255 - (x * 5) - (y * 17));
                }
            }
        }

        return new PngBytes { Width = width, Height = height, ColourType = colourType, Pixels = pixels };
    }
}
