// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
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

    [TestCaseSource(nameof(EveryChunkSize))]
    public void Read_IdatDataCutAtEveryByteOffset_GivesTheSamePixels(int chunkBytes)
    {
        var png = Split() with { IdatChunkBytes = chunkBytes };

        var image = new PngDecoder().Read(new MemoryStream(png.Build()), "memory.png");

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(png.ExpectedRgba()));
    }

    /// <summary>
    /// The places an ancillary chunk may legally sit around a run of IDATs: before it and after it. One
    /// between two IDATs is what makes them not consecutive, which the specification forbids and T3 refuses.
    /// </summary>
    [Test]
    public void Read_AncillaryChunksAroundTheIdats_SkipsThem()
    {
        var png = Image(6, 4, PngBytes.TruecolourWithAlpha) with
        {
            IdatChunkBytes = 8,
            BeforeIdat = [("gAMA", [0, 1, 134, 160]), ("tEXt", "Title\0a picture"u8.ToArray())],
            AfterIdat = [("zzZz", [7, 7, 7]), ("pHYs", [0, 0, 11, 19, 0, 0, 11, 19, 1])],
        };

        var image = new PngDecoder().Read(new MemoryStream(png.Build()), "memory.png");

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(png.ExpectedRgba()));
    }

    [Test]
    public void Read_PlteInATruecolourImage_IgnoresTheSuggestedPalette()
    {
        var png = Image(4, 4, PngBytes.Truecolour) with { BeforeIdat = [("PLTE", new byte[768])] };

        var image = new PngDecoder().Read(new MemoryStream(png.Build()), "memory.png");

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(png.ExpectedRgba()));
    }

    [TestCase(1, 1, PngBytes.TruecolourWithAlpha, TestName = "Read_AnImageOfOnePixel_GivesThatPixel")]
    [TestCase(7, 3, PngBytes.TruecolourWithAlpha, TestName = "Read_AnImageWiderThanItIsTall_GivesItsPixels")]
    [TestCase(3, 7, PngBytes.TruecolourWithAlpha, TestName = "Read_AnImageTallerThanItIsWide_GivesItsPixels")]
    [TestCase(5, 3, PngBytes.Truecolour, TestName = "Read_ARowOfNeitherFourNorEightByteMultiples_GivesItsPixels")]
    public void Read_AtThisSize_GivesItsPixels(int width, int height, byte colourType)
    {
        var png = Image(width, height, colourType) with { RowFilters = [0, 1, 2, 3, 4] };

        var image = new PngDecoder().Read(new MemoryStream(png.Build()), "memory.png");

        Assert.That(image.Width, Is.EqualTo(width));
        Assert.That(image.Height, Is.EqualTo(height));
        Assert.That(image.Pixels.ToArray(), Is.EqualTo(png.ExpectedRgba()));
    }

    [Test]
    public void Read_AStreamHoldingMoreThanThePicture_LeavesItWhereThePictureEnds()
    {
        var png = Image(4, 4, PngBytes.TruecolourWithAlpha).Build();
        using var file = new MemoryStream([.. png, 1, 2, 3]);

        var image = new PngDecoder().Read(file, "memory.png");

        Assert.That(file.Position, Is.EqualTo(png.Length));
        Assert.That(image.Width, Is.EqualTo(4));
    }

    [Test]
    public void Read_BytesRatherThanAStream_GivesTheSamePixels()
    {
        var png = Image(6, 5, PngBytes.TruecolourWithAlpha) with { RowFilters = [4] };

        var image = new PngDecoder().Read(png.Build(), "memory.png");

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(png.ExpectedRgba()));
    }

    [Test]
    public void Read_WhatPngEncoderWrote_GivesBackThePixelsItWasGiven()
    {
        var pixels = new byte[13 * 9 * 3];
        Random.Shared.NextBytes(pixels);
        using var file = new MemoryStream();
        new PngEncoder().Write(file, 13, 9, pixels);
        file.Position = 0;

        var image = new PngDecoder().Read(file, "encoded.png");

        Assert.That(image.Width, Is.EqualTo(13));
        Assert.That(image.Height, Is.EqualTo(9));
        Assert.That(image.Pixels.ToArray(), Is.EqualTo(Opaque(pixels)));
    }

    /// <summary>
    /// The one file in this suite no code of this repo wrote: 64 by 64 tiles through Windows' own PNG codec,
    /// its expected pixels read back out of it by that same codec (how it was made is in progress.md). It is
    /// what catches a decoder that only agrees with <see cref="PngBytes"/>, which shares this repo's reading
    /// of the specification.
    /// </summary>
    [Test]
    public void Read_AFileAnEncoderOutsideThisRepoWrote_GivesThePixelsThatEncoderReadsBack()
    {
        var folder = Path.Combine(Path.GetDirectoryName(ThisFile())!, "outside");

        var image = new PngDecoder().Read(File.ReadAllBytes(Path.Combine(folder, "tiles-64.png")), "tiles-64.png");

        Assert.That(image.Width, Is.EqualTo(64));
        Assert.That(image.Height, Is.EqualTo(64));
        Assert.That(
            image.Pixels.ToArray(),
            Is.EqualTo(File.ReadAllBytes(Path.Combine(folder, "tiles-64.rgba"))));
    }

    /// <summary>
    /// A refusal has to tell an art modder what to export instead, so it names the form the file is in and
    /// the forms the engine reads (questions.md A2 of work/m4-pack-art).
    /// </summary>
    [TestCase((byte)1, (byte)3, (byte)0, "bit depth 1, colour type 3 (a palette)", TestName = "Read_OneBitAChannel_IsRefused")]
    [TestCase((byte)2, (byte)3, (byte)0, "bit depth 2, colour type 3 (a palette)", TestName = "Read_TwoBitsAChannel_IsRefused")]
    [TestCase((byte)4, (byte)3, (byte)0, "bit depth 4, colour type 3 (a palette)", TestName = "Read_FourBitsAChannel_IsRefused")]
    [TestCase((byte)16, (byte)6, (byte)0, "bit depth 16, colour type 6 (red, green and blue with an alpha channel)", TestName = "Read_SixteenBitsAChannel_IsRefused")]
    [TestCase((byte)8, (byte)0, (byte)0, "bit depth 8, colour type 0 (greyscale)", TestName = "Read_Greyscale_IsRefused")]
    [TestCase((byte)8, (byte)3, (byte)0, "bit depth 8, colour type 3 (a palette)", TestName = "Read_APalette_IsRefused")]
    [TestCase((byte)8, (byte)4, (byte)0, "bit depth 8, colour type 4 (greyscale with an alpha channel)", TestName = "Read_GreyscaleWithAnAlphaChannel_IsRefused")]
    [TestCase((byte)8, (byte)5, (byte)0, "bit depth 8, colour type 5 (no colour type PNG defines)", TestName = "Read_AColourTypePngDoesNotDefine_IsRefused")]
    [TestCase((byte)8, (byte)6, (byte)1, "its pixels are interlaced", TestName = "Read_Interlaced_IsRefused")]
    public void Read_AFormOutsideTheSupportedSet_IsRefused(
        byte bitDepth,
        byte colourType,
        byte interlace,
        string says)
    {
        var png = Image(4, 4, PngBytes.TruecolourWithAlpha) with
        {
            BitDepth = bitDepth,
            ColourType = colourType,
            Interlace = interlace,
        };
        var decoder = new PngDecoder();
        var bytes = png.Build();

        var refusal = Assert.Throws<PngFormatException>(() => decoder.Read(bytes, "packs/mod/art/odd.png"));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.StartWith("packs/mod/art/odd.png is not a PNG this engine reads:"));
            Assert.That(refusal.Message, Does.Contain(says));
            Assert.That(
                refusal.Message,
                Does.Contain("this engine reads eight-bit images that are not interlaced, whose pixels are red, "
                    + "green and blue with or without an alpha channel (PNG bit depth 8, colour type 2 or 6)"));
        });
    }

    [Test]
    public void Read_AnImageWiderThanTheLimitAllows_IsRefused()
    {
        var decoder = new PngDecoder(new PngLimits { MaxDimension = 4 });
        var bytes = Image(5, 2, PngBytes.TruecolourWithAlpha).Build();

        var refusal = Assert.Throws<PngFormatException>(() => decoder.Read(bytes, "wide.png"));

        Assert.That(refusal!.Message, Does.Contain("4"));
    }

    [Test]
    public void Read_MorePixelsThanTheLimitAllows_IsRefused()
    {
        var decoder = new PngDecoder(new PngLimits { MaxPixels = 8 });
        var bytes = Image(3, 3, PngBytes.TruecolourWithAlpha).Build();

        var refusal = Assert.Throws<PngFormatException>(() => decoder.Read(bytes, "big.png"));

        Assert.That(refusal!.Message, Does.Contain("9 pixels"));
    }

    [Test]
    public void Read_AChunkLongerThanTheLimitAllows_IsRefused()
    {
        var decoder = new PngDecoder(new PngLimits { MaxChunkBytes = 16 });
        var bytes = Image(3, 3, PngBytes.TruecolourWithAlpha) with { BeforeIdat = [("tEXt", new byte[32])] };

        var refusal = Assert.Throws<PngFormatException>(() => decoder.Read(bytes.Build(), "long-chunk.png"));

        Assert.That(refusal!.Message, Does.StartWith("long-chunk.png is not a PNG this engine reads:"));
        Assert.That(refusal.Message, Does.Contain("32"));
        Assert.That(refusal.Message, Does.Contain("16"));
    }

    [Test]
    public void Read_MoreInflatedBytesThanTheLimitAllows_IsRefused()
    {
        var decoder = new PngDecoder(new PngLimits { MaxInflatedBytes = 32 });
        var bytes = Image(4, 3, PngBytes.TruecolourWithAlpha).Build();

        var refusal = Assert.Throws<PngFormatException>(() => decoder.Read(bytes, "wide-rows.png"));

        Assert.That(refusal!.Message, Does.StartWith("wide-rows.png is not a PNG this engine reads:"));
        Assert.That(refusal.Message, Does.Contain("51"));
        Assert.That(refusal.Message, Does.Contain("32"));
    }

    [Test]
    public void PngDecoder_MorePixelsThanAnArrayOfThemHolds_IsRefused()
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => new PngDecoder(new PngLimits { MaxPixels = 600_000_000 }));

        Assert.That(refusal!.Message, Does.Contain("MaxPixels"));
        Assert.That(refusal.Message, Does.Contain("536870911"));
    }

    [Test]
    public void PngDecoder_AWiderImageThanARowOfItHolds_IsRefused()
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => new PngDecoder(new PngLimits { MaxDimension = 600_000_000 }));

        Assert.That(refusal!.Message, Does.Contain("MaxDimension"));
        Assert.That(refusal.Message, Does.Contain("536870911"));
    }

    private static IEnumerable<int> EveryChunkSize() => Enumerable.Range(1, Split().DeflatedBytes);

    /// <summary>A picture small enough that every cut of its deflated data is one test case.</summary>
    private static PngBytes Split() => Image(4, 3, PngBytes.TruecolourWithAlpha) with { RowFilters = [0, 3, 4] };

    private static byte[] Opaque(ReadOnlySpan<byte> rgb)
    {
        var rgba = new byte[rgb.Length / 3 * 4];
        for (var pixel = 0; pixel * 3 < rgb.Length; pixel++)
        {
            rgb.Slice(pixel * 3, 3).CopyTo(rgba.AsSpan(pixel * 4));
            rgba[(pixel * 4) + 3] = 255;
        }

        return rgba;
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;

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
