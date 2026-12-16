// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Draws column <paramref name="column"/> of <paramref name="table"/>'s grid, which holds decimal numbers,
/// into <paramref name="rasterizer"/>'s canvas. The seam <see cref="GridStoreImage"/> hands a decimal column
/// out through: a scale over decimal values needs arithmetic on them, which a simulation assembly may not do
/// (design section 5), so the drawing lives in an assembly with no tier and is passed in. It reads the column
/// and writes nothing, so the world's hashes are what they would have been with no picture drawn.
/// </summary>
/// <param name="rasterizer">The rasterizer whose canvas the pixels are painted into.</param>
/// <param name="table">The grid table store to read from.</param>
/// <param name="column">Which of its columns to draw, numbered from 0.</param>
/// <param name="shape">The grid the store's rows are, which says how wide the picture is.</param>
/// <returns>The picture and its description, which the caller completes with the store and the column.</returns>
public delegate FieldImage DecimalFieldDrawing(
    FieldRasterizer rasterizer,
    TableStore table,
    int column,
    GridShape shape);
