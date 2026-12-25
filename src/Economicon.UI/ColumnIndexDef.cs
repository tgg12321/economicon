// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Which column of the rows a widget is bound to it reads, for a kind that reads one of them rather than all
/// of them, which is what a bar chart does. A record of its own so the field holding it can be left out: a
/// def file has no optional number, only an optional record (<see cref="PixelsDef"/>).
/// </summary>
public sealed record ColumnIndexDef
{
    /// <summary>The column's place among the columns of a row, the first being zero.</summary>
    public required long Index { get; init; }
}
