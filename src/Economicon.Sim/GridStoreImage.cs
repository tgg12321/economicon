// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Draws one column of a grid table store as a picture, so map-like world state (heights, temperatures,
/// prices by province) can be looked at without a window (design section 9). The store says which rows are
/// which cells through its <see cref="TableStore.Shape"/>, and the values are coloured by
/// <see cref="FieldRamp"/> exactly as any grid of numbers is.
/// </summary>
public static class GridStoreImage
{
    /// <summary>
    /// Draws column <paramref name="column"/> of the store <paramref name="store"/> of
    /// <paramref name="world"/>, between two of its ticks. Nothing is written: the world's state, its store
    /// hashes and its hash trail are what they would have been with no picture drawn.
    /// </summary>
    /// <param name="rasterizer">
    /// The rasterizer to draw with, which owns the pixels it returns: they are overwritten by its next image.
    /// </param>
    /// <param name="world">The world whose state is drawn.</param>
    /// <param name="store">The <c>pack:name</c> of the grid table store to draw from.</param>
    /// <param name="column">Which of the store's columns to draw, numbered from 0.</param>
    /// <param name="drawingDecimals">
    /// What draws a column of decimal numbers, which no simulation assembly can draw itself
    /// (<see cref="DecimalFieldDrawing"/>). None, and a column of them is refused.
    /// </param>
    /// <returns>
    /// The picture and its description, which names <paramref name="store"/> and
    /// <paramref name="column"/> beside the grid's size, the range its colours stand for and the ramp
    /// (<see cref="FieldImageJson"/>).
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="rasterizer"/> or <paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// No module registered a store under <paramref name="store"/>, the store is not a table store, it was
    /// registered with no grid shape, the column holds decimal numbers and
    /// <paramref name="drawingDecimals"/> is none, or the column holds something no picture is drawn from.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The store has no column <paramref name="column"/>.</exception>
    public static FieldImage Of(
        FieldRasterizer rasterizer,
        World world,
        NamespacedId store,
        int column,
        DecimalFieldDrawing? drawingDecimals = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        return Of(rasterizer, world.GetStore(store), column, drawingDecimals);
    }

    // Takes the store itself, so the one case no world can present - a store that is not a table of columns -
    // is still checked, and the check is reachable by the test that pins its message.
    internal static FieldImage Of(
        FieldRasterizer rasterizer,
        IStateStore store,
        int column,
        DecimalFieldDrawing? drawingDecimals = null)
    {
        ArgumentNullException.ThrowIfNull(rasterizer);
        ArgumentNullException.ThrowIfNull(store);

        if (store is not TableStore table)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Store '{store.Id}' is not a table store: a picture is drawn from one column of a table store's grid."),
                nameof(store));
        }

        if (table.Shape is not { } shape)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Table store '{table.Id}' has no grid shape, so its {table.RowCount} rows are no grid: a store is registered with a width and a height to be drawn."),
                nameof(store));
        }

        var elementType = DrawableTypeOf(table.Id, column, table.ColumnTypeAt(column));
        if (elementType is FieldElementType.Binary64 or FieldElementType.Binary32)
        {
            if (drawingDecimals is null)
            {
                throw new ArgumentException(
                    FormattableString.Invariant(
                        $"Table store '{table.Id}' holds decimal numbers in column {column}: a picture of ")
                    + "those is coloured where arithmetic on them is allowed, and no drawing for them was given.",
                    nameof(drawingDecimals));
            }

            var drawn = drawingDecimals(rasterizer, table, column, shape);
            return new FieldImage(drawn.Pixels, drawn.Description with { Store = table.Id, Column = column });
        }

        // Read, never Write: handing a column out to write would mark the store written and have it hashed
        // again, and a picture may not move a world's hashes.
        var image = elementType == FieldElementType.Whole
            ? rasterizer.Render(shape.Width, shape.Height, table.Read<long>(column))
            : rasterizer.Render(shape.Width, shape.Height, table.Read<Fixed64>(column));

        return new FieldImage(image.Pixels, image.Description with { Store = table.Id, Column = column });
    }

    // What kind of number a column of this type holds, for the one read the picture makes. Internal and taking
    // the type rather than the store: a table store holds narrower whole numbers and content references too,
    // which no ramp colours, so this is where they are refused, and the test of that message calls it here.
    internal static FieldElementType DrawableTypeOf(NamespacedId store, int column, Type columnType)
    {
        if (columnType == typeof(long))
        {
            return FieldElementType.Whole;
        }

        if (columnType == typeof(Fixed64))
        {
            return FieldElementType.Fixed64;
        }

        // Decimal columns by their type code, because a tier L assembly may not name their types (ECON0100).
        if (DecimalNumber.Is(columnType))
        {
            return Type.GetTypeCode(columnType) is TypeCode.Double
                ? FieldElementType.Binary64
                : FieldElementType.Binary32;
        }

        throw new ArgumentException(
            FormattableString.Invariant(
                $"Table store '{store}' holds {columnType} in column {column}: a picture is drawn from a column ")
            + FormattableString.Invariant(
                $"of {typeof(long)}, {typeof(Fixed64)}, {DecimalNumber.Names}."),
            nameof(column));
    }
}
