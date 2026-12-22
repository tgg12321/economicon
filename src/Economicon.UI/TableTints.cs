// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The colours a table draws in, handed in by whoever draws it. A table invents no colour of its own: a game
/// or a mod reads these from its own content and passes them per frame.
/// </summary>
/// <param name="RowBackground">The fill behind a whole row, across every column.</param>
/// <param name="CellBox">The fill of one cell, drawn over the row's background.</param>
/// <param name="Text">The colour a cell's glyphs are drawn in.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct TableTints(Rgba RowBackground, Rgba CellBox, Rgba Text);
