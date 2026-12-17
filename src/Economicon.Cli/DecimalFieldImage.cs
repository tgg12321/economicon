// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// Draws a grid store's column of decimal numbers as a field image: the colour of a cell is where its value
/// falls between the grid's lowest and highest finite cell, and a cell that is no number or an endless one
/// takes <see cref="FieldRamp.OffScale"/> and is counted apart. A scale over decimal values needs arithmetic
/// on them, which a simulation assembly of the lockstep tier may not do (design section 5), so it lives here,
/// in an assembly with no tier, and is handed to <see cref="GridStoreImage.Of(FieldRasterizer, World,
/// NamespacedId, int, DecimalFieldDrawing?)"/> as the drawing for such a column.
/// </summary>
internal static class DecimalFieldImage
{
    // How finely the ramp's scale is divided for a decimal cell. The ramp itself is 2,040 steps, so a scale
    // of a million lands every cell within a five-hundredth of a step of its value's place on the ramp, and
    // the ramp rounds the rest away.
    private const long Positions = 1_000_000;

    /// <summary>
    /// Draws column <paramref name="column"/> of <paramref name="table"/>, which holds decimal numbers, into
    /// <paramref name="rasterizer"/>'s canvas, as a grid of the shape <paramref name="shape"/> gives. Reads
    /// the column and writes nothing, so a world's hashes are what they would have been with no picture.
    /// </summary>
    internal static FieldImage Of(FieldRasterizer rasterizer, TableStore table, int column, GridShape shape) =>
        table.ColumnTypeAt(column) == typeof(double)
            ? Draw(rasterizer, table.Read<double>(column), shape, FieldElementType.Binary64)
            : Draw(rasterizer, table.Read<float>(column), shape, FieldElementType.Binary32);

    private static FieldImage Draw<T>(
        FieldRasterizer rasterizer, ReadOnlySpan<T> values, GridShape shape, FieldElementType elementType)
        where T : unmanaged, IFloatingPointIeee754<T>
    {
        var (lowest, highest, notANumber, endless) = Range(values);

        // The widest range there is does not fit in a decimal number, so where the span overflows both ends
        // and every cell are halved first, which costs no accuracy: halving is exact.
        var halves = T.One + T.One;
        var scale = T.IsFinite(highest - lowest) ? T.One : halves;
        var floor = lowest / scale;
        var span = (highest / scale) - floor;

        var pixels = rasterizer.Canvas(shape.Width, shape.Height);
        for (var cell = 0; cell < values.Length; cell++)
        {
            var colour = T.IsFinite(values[cell])
                ? FieldRamp.ColourOf(PositionOf((values[cell] / scale) - floor, span), 0, Positions)
                : FieldRamp.OffScale;
            var pixel = cell * 3;
            pixels[pixel] = colour.Red;
            pixels[pixel + 1] = colour.Green;
            pixels[pixel + 2] = colour.Blue;
        }

        var drawn = lowest <= highest;
        return new FieldImage(
            pixels,
            FieldRamp.DescriptionOf(shape.Width, shape.Height, elementType) with
            {
                MinimumText = drawn ? Text(lowest) : null,
                MaximumText = drawn ? Text(highest) : null,
                NotANumberCells = notANumber,
                InfiniteCells = endless,
            });
    }

    // The range of the finite cells alone, and how many of the rest there were of each kind. With no finite
    // cell at all the two ends stay crossed, which is how a picture says there is no scale to place a cell on.
    private static (T Lowest, T Highest, int NotANumber, int Endless) Range<T>(ReadOnlySpan<T> values)
        where T : unmanaged, IFloatingPointIeee754<T>
    {
        var notANumber = 0;
        var endless = 0;
        var lowest = T.PositiveInfinity;
        var highest = T.NegativeInfinity;
        foreach (var value in values)
        {
            if (T.IsNaN(value))
            {
                notANumber++;
            }
            else if (T.IsInfinity(value))
            {
                endless++;
            }
            else
            {
                lowest = T.Min(lowest, value);
                highest = T.Max(highest, value);
            }
        }

        return (lowest, highest, notANumber, endless);
    }

    // Where a cell this far above the lowest finite cell sits on the ramp's scale. A grid of one value over
    // and over has no span to place it along, and takes the ramp's own answer for that: its lowest colour.
    private static long PositionOf<T>(T above, T span)
        where T : unmanaged, IFloatingPointIeee754<T> =>
        span > T.Zero
            ? long.CreateSaturating(T.Round(above / span * T.CreateChecked(Positions)))
            : 0;

    // The shortest text a decimal number reads back from exactly, which is also JSON's own way of writing a
    // number, so a description carries it into the field image's JSON unchanged.
    private static string Text<T>(T value)
        where T : unmanaged, IFloatingPointIeee754<T> =>
        value.ToString(null, CultureInfo.InvariantCulture);
}
