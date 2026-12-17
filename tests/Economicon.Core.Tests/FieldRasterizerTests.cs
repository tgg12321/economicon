// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class FieldRasterizerTests
{
    // A grid whose six values are distinct and span 0..8, so each falls on a stop exactly: the highest value
    // is in the top-left corner and the lowest in the bottom-right, which no flip of the image survives.
    private static readonly long[] Orientation = [8, 1, 2, 3, 4, 0];

    [Test]
    public void Render_AThreeByTwoGrid_DrawsRowZeroAtTheTopAndXGrowingRight()
    {
        var pixels = new FieldRasterizer().Render(width: 3, height: 2, Orientation).Pixels.ToArray();

        Assert.That(
            pixels,
            Is.EqualTo(new byte[]
            {
                253, 231, 37,  71, 45, 123,  59, 82, 139,
                44, 114, 142,  33, 145, 140, 68, 1, 84,
            }));
    }

    [Test]
    public void Render_AGrid_DescribesItsSizeItsTypeItsRangeAndItsMapping()
    {
        var description = new FieldRasterizer().Render(width: 3, height: 2, Orientation).Description;

        Assert.That(description.Width, Is.EqualTo(3));
        Assert.That(description.Height, Is.EqualTo(2));
        Assert.That(description.ElementType, Is.EqualTo(FieldElementType.Whole));
        Assert.That(description.Minimum, Is.EqualTo(0));
        Assert.That(description.Maximum, Is.EqualTo(8));
        Assert.That(description.Mapping, Is.EqualTo(FieldRamp.Name));
        Assert.That(description.Stops.ToArray(), Is.EqualTo(FieldRamp.Stops.ToArray()));
    }

    [Test]
    public void Render_ASingleCell_IsOnePixelOfTheFirstStop()
    {
        var image = new FieldRasterizer().Render(width: 1, height: 1, new long[] { 17 });

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(new byte[] { 68, 1, 84 }));
        Assert.That(image.Description.Minimum, Is.EqualTo(17));
        Assert.That(image.Description.Maximum, Is.EqualTo(17));
    }

    [Test]
    public void Render_EveryValueEqual_IsEveryPixelTheFirstStop() =>
        Assert.That(
            new FieldRasterizer().Render(width: 2, height: 2, new long[] { -5, -5, -5, -5 }).Pixels.ToArray(),
            Is.EqualTo(new byte[] { 68, 1, 84, 68, 1, 84, 68, 1, 84, 68, 1, 84 }));

    [Test]
    public void Render_AGridOfTheWholeLongRange_HitsBothEndsOfTheRampWithoutOverflowing()
    {
        var image = new FieldRasterizer().Render(
            width: 3,
            height: 1,
            new[] { long.MinValue, 0L, long.MaxValue });

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(new byte[] { 68, 1, 84, 33, 145, 140, 253, 231, 37 }));
        Assert.That(image.Description.Minimum, Is.EqualTo(long.MinValue));
        Assert.That(image.Description.Maximum, Is.EqualTo(long.MaxValue));
    }

    [Test]
    public void Render_AGridOfNegativeValues_SpreadsThemOverTheWholeRamp()
    {
        var image = new FieldRasterizer().Render(width: 3, height: 1, new long[] { -30, -22, -14 });

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(new byte[] { 68, 1, 84, 33, 145, 140, 253, 231, 37 }));
        Assert.That(image.Description.Minimum, Is.EqualTo(-30));
        Assert.That(image.Description.Maximum, Is.EqualTo(-14));
    }

    [Test]
    public void Render_AFixed64Grid_DrawsItsRawValuesExactlyAsALongGridWould()
    {
        long[] raws = [8, 1, 2, 3, 4, 0];
        var fixedValues = Array.ConvertAll(raws, Fixed64.FromRaw);

        var fixedImage = new FieldRasterizer().Render(width: 3, height: 2, fixedValues);

        Assert.That(
            fixedImage.Pixels.ToArray(),
            Is.EqualTo(new FieldRasterizer().Render(width: 3, height: 2, raws).Pixels.ToArray()));
        Assert.That(fixedImage.Description.ElementType, Is.EqualTo(FieldElementType.Fixed64));
        Assert.That(fixedImage.Description.Minimum, Is.EqualTo(0));
        Assert.That(fixedImage.Description.Maximum, Is.EqualTo(8));
    }

    [Test]
    public void Render_AFixed64GridOfTheWidestValues_HitsBothEndsOfTheRamp()
    {
        var image = new FieldRasterizer().Render(
            width: 2,
            height: 1,
            new[] { Fixed64.MinValue, Fixed64.MaxValue });

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(new byte[] { 68, 1, 84, 253, 231, 37 }));
        Assert.That(image.Description.Minimum, Is.EqualTo(Fixed64.MinValue.Raw));
        Assert.That(image.Description.Maximum, Is.EqualTo(Fixed64.MaxValue.Raw));
    }

    [Test]
    public void Render_ASmallerGridAfterALargerOne_ReturnsOnlyTheSmallerGridsPixels()
    {
        var rasterizer = new FieldRasterizer();
        _ = rasterizer.Render(width: 4, height: 4, new long[16]);

        var image = rasterizer.Render(width: 2, height: 1, new long[] { 0, 8 });

        Assert.That(image.Pixels.Length, Is.EqualTo(2 * 1 * 3));
        Assert.That(image.Pixels.ToArray(), Is.EqualTo(new byte[] { 68, 1, 84, 253, 231, 37 }));
    }

    [Test]
    public void Canvas_AGrid_IsThreeBytesACellAndStartsAtNothing()
    {
        var canvas = new FieldRasterizer().Canvas(width: 3, height: 2);

        Assert.That(canvas.Length, Is.EqualTo(3 * 2 * 3));
        Assert.That(canvas.ToArray(), Is.All.Zero);
    }

    [Test]
    public void Canvas_AfterALargerPicture_IsOnlyItsOwnCellsAndReusesTheBuffer()
    {
        // The buffer a picture left behind is longer than the next canvas needs, and a caller that painted
        // the whole of it would write pixels of the larger picture into the smaller one's bytes.
        var rasterizer = new FieldRasterizer();
        rasterizer.Render(width: 3, height: 2, Orientation);

        var canvas = rasterizer.Canvas(width: 2, height: 2);

        Assert.That(canvas.Length, Is.EqualTo(2 * 2 * 3));
    }

    [Test]
    public void Canvas_AGridOfNoCells_ThrowsNamingTheSize() =>
        Assert.That(
            () => new FieldRasterizer().Canvas(width: 0, height: 2),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                .Contains("A grid is at least one cell wide."));

    [Test]
    public void Render_AGridWrittenByTheEncoder_ReadsBackAsTheSamePixels()
    {
        using var stream = new MemoryStream();
        var image = new FieldRasterizer().Render(width: 3, height: 2, Orientation);
        var pixels = image.Pixels.ToArray();

        new PngEncoder().Write(stream, image.Description.Width, image.Description.Height, image.Pixels);

        var png = PngFile.Read(stream.ToArray());
        Assert.That(png.Width, Is.EqualTo(3));
        Assert.That(png.Height, Is.EqualTo(2));
        Assert.That(png.Pixels, Is.EqualTo(pixels));
    }

    // A caller that knows where the grid came from says so by describing the picture it was just handed:
    // the pixels stay the rasterizer's, and only the description grows (work/m2-field-images, T8).
    [Test]
    public void Constructor_GivenPixelsAndADescription_HoldsBoth()
    {
        var drawn = new FieldRasterizer().Render(width: 3, height: 2, Orientation);

        var described = new FieldImage(drawn.Pixels, drawn.Description with { Column = 1 });

        Assert.That(described.Pixels.ToArray(), Is.EqualTo(drawn.Pixels.ToArray()));
        Assert.That(described.Description, Is.EqualTo(drawn.Description with { Column = 1 }));
    }
}
