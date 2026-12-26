// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One column of a table written in a layout file: the name above it, which a click on sorts the table by,
/// and how wide it is in logical pixels. What the column holds is not written here at all: it comes from the
/// rows the table is bound to, so a file cannot say a column is text where the view model publishes a number
/// (work/m5-layout-files/progress.md, the T3 decision).
/// </summary>
public sealed record ColumnDef
{
    /// <summary>The name above the column, which a click on sorts the table by that column.</summary>
    public required string Header { get; init; }

    /// <summary>How wide the column is, in logical pixels.</summary>
    public required long Width { get; init; }

    /// <summary>
    /// How many decimal places a fixed-point value in this column shows, 0 to 10, rounded to the nearest and
    /// never cut. Nothing written shows every place the value has, which is the ten that tell two values
    /// apart. A column of whole numbers or of text shows no places and ignores this.
    /// </summary>
    public PlacesDef? Places { get; init; }
}
