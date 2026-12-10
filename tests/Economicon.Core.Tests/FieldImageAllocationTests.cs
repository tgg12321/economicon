// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// What a repeated picture costs in memory. Drawing is free after the first picture: one rasterizer and one
/// encoder keep the buffers of the largest picture they have been given, so every picture after it draws and
/// filters into buffers that already exist. Encoding is not quite free, and cannot be: .NET 10 has no
/// deflater that can be reused for a second stream and no streamless encoder, so each picture allocates the
/// compressor's object graph (Q1, work/m2-field-images/questions.md, chosen by the session under the owner's
/// overnight delegation and waiting on his review). What is held
/// here is that the cost is a fixed scrap a picture and not a cost that grows with the picture.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class FieldImageAllocationTests
{
    private const int WarmUpRuns = 4;
    private const int MeasuredRuns = 50;

    // The allowance econ bench holds the field-image scenario to, per picture (EngineSuite). The measured
    // cost is 280 bytes; a regression that allocated per pixel, per row or on the large object heap would be
    // thousands of times past this.
    private const int BytesAllowedPerPicture = 512;

    // Two sizes, the larger sixteen times the smaller in pixels, so a cost that grew with the picture at all
    // would show as a difference between them. Both are small enough to stay inside the fast tier's second
    // in a Debug build; the 2,048 x 2,048 picture the benchmark scenario draws is measured by econ bench
    // itself, against this same allowance.
    private const int SmallSide = 16;
    private const int LargeSide = 64;

    private int _pixelsDrawn;

    private long _bytesWritten;

    // The rasterizer's inner loop runs once a cell at the size a whole map is drawn at, so a byte there
    // would be a byte a cell. The pixel buffer is made on the first picture and kept, so nothing after it
    // touches the heap: the colours are structs picked out of a read-only ramp.
    [Test]
    public void Render_TheSameSizeRepeatedly_AllocatesNothingAfterTheFirstPicture()
    {
        var rasterizer = new FieldRasterizer();
        var values = FieldGrids.Spread(LargeSide, LargeSide, counterBase: 1);

        var allocated = Allocation.Measure(
            WarmUpRuns, MeasuredRuns, _ => _pixelsDrawn = Drawn(rasterizer, LargeSide, values));

        Assert.That(allocated, Is.Zero);
        Assert.That(_pixelsDrawn, Is.EqualTo(LargeSide * LargeSide * 3));
    }

    // A Fixed64 grid is read in place as its raw counts rather than copied into a long array, so it is held
    // to the same zero as a grid of whole numbers.
    [Test]
    public void Render_AFixed64GridRepeatedly_AllocatesNothingAfterTheFirstPicture()
    {
        var rasterizer = new FieldRasterizer();
        var raws = FieldGrids.AroundOne(LargeSide, LargeSide, counterBase: 2);
        var values = new Fixed64[raws.Length];
        for (var cell = 0; cell < raws.Length; cell++)
        {
            values[cell] = Fixed64.FromRaw(raws[cell]);
        }

        var allocated = Allocation.Measure(
            WarmUpRuns,
            MeasuredRuns,
            _ => _pixelsDrawn = rasterizer.Render(LargeSide, LargeSide, values.AsSpan()).Pixels.Length);

        Assert.That(allocated, Is.Zero);
        Assert.That(_pixelsDrawn, Is.EqualTo(LargeSide * LargeSide * 3));
    }

    // The whole tool path a picture takes: draw, filter the rows, deflate and write. Everything but the
    // compressor is already free, so what is left is the compressor's own object graph, well inside the
    // allowance the benchmark scenario is held to.
    [TestCase(SmallSide, TestName = "{m}(a small picture)")]
    [TestCase(LargeSide, TestName = "{m}(sixteen times the pixels)")]
    public void RenderAndWrite_TheSameSizeRepeatedly_AllocatesNoMoreThanTheAllowanceAPicture(int side)
    {
        var allocated = PerPictureOf(side);

        Assert.That(allocated, Is.LessThanOrEqualTo((long)BytesAllowedPerPicture * MeasuredRuns));
        Assert.That(_bytesWritten, Is.GreaterThan(0));
    }

    // The one thing that makes the allowance safe to grant: the scrap is the compressor's and nothing else's,
    // so it does not grow with the picture. Sixteen times the pixels costs the same bytes, which no cost per
    // pixel, per row or on the large object heap could do.
    [Test]
    public void RenderAndWrite_SixteenTimesThePixels_CostsTheSameBytes()
    {
        var ofASmallPicture = PerPictureOf(SmallSide);
        var ofALargePicture = PerPictureOf(LargeSide);

        Assert.That(ofALargePicture, Is.EqualTo(ofASmallPicture));
    }

    private static int Drawn(FieldRasterizer rasterizer, int side, long[] values) =>
        rasterizer.Render(side, side, values.AsSpan()).Pixels.Length;

    // The bytes the measured pictures of this size allocated. The rasterizer, the encoder and the stream are
    // the caller's and are made once: the warm-up pictures are what grow their buffers, so a measured
    // picture draws, filters and writes into buffers that already exist, as the benchmark scenario's do.
    private long PerPictureOf(int side)
    {
        var rasterizer = new FieldRasterizer();
        var encoder = new PngEncoder();
        var values = FieldGrids.Spread(side, side, counterBase: 3);
        using var destination = new MemoryStream();

        return Allocation.Measure(
            WarmUpRuns,
            MeasuredRuns,
            _ =>
            {
                destination.Position = 0;
                var image = rasterizer.Render(side, side, values.AsSpan());
                encoder.Write(destination, side, side, image.Pixels);
                _bytesWritten = destination.Position;
            });
    }
}
