// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// Draws a grid of numbers as a picture, one pixel a cell, colouring each cell by where its value falls
/// between the grid's lowest and highest through <see cref="FieldRamp"/>. The values arrive row by row from
/// the top of the image, with x growing to the right.
/// </summary>
/// <remarks>
/// One rasterizer draws any number of images, one at a time, and keeps the pixel buffer of the largest it has
/// drawn, so drawing that size again allocates nothing. Its images are a tool path between ticks, never part
/// of a tick.
/// </remarks>
public sealed class FieldRasterizer
{
    private const int BytesPerPixel = 3;

    private byte[] _pixels = [];

    /// <summary>Draws a grid of whole numbers given row by row from the top of the image.</summary>
    /// <param name="width">The grid's width in cells, at least 1.</param>
    /// <param name="height">The grid's height in cells, at least 1.</param>
    /// <param name="values">
    /// The cells row by row from the top, x growing to the right: exactly <paramref name="width"/> x
    /// <paramref name="height"/> values.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A dimension is below 1, or the grid holds more cells than <see cref="PngEncoder.MaxPixels"/>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="values"/> is not one value for each cell.</exception>
    public FieldImage Render(int width, int height, ReadOnlySpan<long> values) =>
        Draw(width, height, values, FieldElementType.Whole);

    /// <summary>
    /// Draws a grid of <see cref="Fixed64"/> values, by their raw counts of 2⁻³² steps and so exactly as a
    /// grid of those counts as whole numbers would be drawn.
    /// </summary>
    /// <param name="width">The grid's width in cells, at least 1.</param>
    /// <param name="height">The grid's height in cells, at least 1.</param>
    /// <param name="values">
    /// The cells row by row from the top, x growing to the right: exactly <paramref name="width"/> x
    /// <paramref name="height"/> values.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A dimension is below 1, or the grid holds more cells than <see cref="PngEncoder.MaxPixels"/>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="values"/> is not one value for each cell.</exception>
    public FieldImage Render(int width, int height, ReadOnlySpan<Fixed64> values) =>
        // A Fixed64 is one long and nothing else, so its raw counts are read in place rather than copied.
        Draw(width, height, MemoryMarshal.Cast<Fixed64, long>(values), FieldElementType.Fixed64);

    /// <summary>
    /// The pixels of a <paramref name="width"/> by <paramref name="height"/> image for a caller that colours
    /// its own cells, three bytes a cell - red, green and blue - row by row from the top. For a grid this
    /// rasterizer cannot colour itself: decimal numbers, whose scale is worked out where floating-point
    /// arithmetic is allowed. The span is this rasterizer's own buffer and lasts only until it is next drawn
    /// into, so a caller hands it straight to <see cref="FieldImage"/>.
    /// </summary>
    /// <param name="width">The image's width in cells, at least 1.</param>
    /// <param name="height">The image's height in cells, at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A dimension is below 1, or the image holds more cells than <see cref="PngEncoder.MaxPixels"/>.
    /// </exception>
    public Span<byte> Canvas(int width, int height) => Pixels((int)CheckGrid(width, height) * BytesPerPixel);

    // The number of cells a grid of this size holds, refusing a size no field image can be drawn at.
    private static long CheckGrid(int width, int height)
    {
        if (width < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "A grid is at least one cell wide.");
        }

        if (height < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "A grid is at least one cell tall.");
        }

        var cells = (long)width * height;
        if (cells > PngEncoder.MaxPixels)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                cells,
                FormattableString.Invariant(
                    $"A grid of {width} by {height} holds {cells} cells; a field image holds at most ")
                + FormattableString.Invariant($"{PngEncoder.MaxPixels}."));
        }

        return cells;
    }

    // The lowest and highest value in the grid, which the ramp is stretched between.
    private static (long Minimum, long Maximum) Range(ReadOnlySpan<long> values)
    {
        var minimum = values[0];
        var maximum = values[0];
        foreach (var value in values)
        {
            minimum = DMath.Min(minimum, value);
            maximum = DMath.Max(maximum, value);
        }

        return (minimum, maximum);
    }

    private FieldImage Draw(int width, int height, ReadOnlySpan<long> values, FieldElementType elementType)
    {
        var cells = CheckGrid(width, height);
        if (values.Length != cells)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"A grid of {width} by {height} needs {cells} values, one for each cell; {values.Length} were ")
                + "given.",
                nameof(values));
        }

        var (minimum, maximum) = Range(values);

        var pixels = Pixels(values.Length * BytesPerPixel);
        for (var cell = 0; cell < values.Length; cell++)
        {
            var colour = FieldRamp.ColourOf(values[cell], minimum, maximum);
            var pixel = cell * BytesPerPixel;
            pixels[pixel] = colour.Red;
            pixels[pixel + 1] = colour.Green;
            pixels[pixel + 2] = colour.Blue;
        }

        return new FieldImage(
            pixels,
            new FieldImageDescription(
                width,
                height,
                elementType,
                minimum,
                maximum,
                FieldRamp.Name,
                FieldRamp.StopMemory));
    }

    private Span<byte> Pixels(int length)
    {
        if (_pixels.Length < length)
        {
            _pixels = new byte[length];
        }

        return _pixels.AsSpan(0, length);
    }
}
