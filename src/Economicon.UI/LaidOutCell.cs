// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>A cell of a table, with the row and column it reads, where the table put it and how its text sat.</summary>
/// <param name="Position">
/// Where the cell's row sits in the order the table shows, counted from the first row of that order. It is
/// the row itself only while the table is unsorted.
/// </param>
/// <param name="Row">The row of the source the cell reads.</param>
/// <param name="Column">The column of the source the cell reads.</param>
/// <param name="Rectangle">Where the table put the cell, in the tree's coordinates.</param>
/// <param name="TextWidth">
/// How wide the cell's text came out, which is the value's whole width whether or not it fits
/// <paramref name="Rectangle"/>: the table never shortens a value to its column, and whoever draws it clips.
/// </param>
/// <param name="Baseline">
/// The y the cell's first line of text sits on, in the tree's coordinates: the top of the cell plus the
/// face's ascent, so text hangs from the top of its row.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct LaidOutCell(
    int Position, int Row, int Column, LaidOutRect Rectangle, int TextWidth, int Baseline);
