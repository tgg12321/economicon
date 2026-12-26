// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The colours a table draws in, read from the resolved style of its kind and of its header class by
/// <see cref="TableType"/>. A table invents no colour of its own; a game or a mod sets these in a theme.
/// </summary>
/// <param name="RowBackground">The fill behind a whole row, across every column.</param>
/// <param name="CellBox">The fill of one cell, drawn over the row's background.</param>
/// <param name="Text">The colour a cell's and a header's glyphs are drawn in.</param>
/// <param name="Header">The fill of a column's header, across the strip above the rows.</param>
/// <param name="SortedHeader">The fill of the header of the column the table is sorted by.</param>
/// <param name="SelectedRow">The fill behind the row a click picked, in place of the row's own.</param>
/// <param name="SelectedRowText">The colour that row's glyphs are drawn in, over that fill.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct TableTints(
    Rgba RowBackground,
    Rgba CellBox,
    Rgba Text,
    Rgba Header,
    Rgba SortedHeader,
    Rgba SelectedRow,
    Rgba SelectedRowText);
