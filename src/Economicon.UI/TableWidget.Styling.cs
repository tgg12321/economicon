// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <content>How a theme styles the table: its header strip, the height of its rows and the size of its text.</content>
public sealed partial class TableWidget
{
    /// <summary>The style class the header strip is styled by, over the plain style of the table kind.</summary>
    public static string HeaderStyleClass => "header";

    /// <summary>
    /// The number of the style the header strip is drawn from, which the tree resolves from
    /// <see cref="HeaderStyleClass"/> when the theme changes.
    /// </summary>
    internal int HeaderStyle { get; private set; }

    internal void HeaderIsStyledBy(int style) => HeaderStyle = style;

    /// <summary>
    /// Lays the rows out this high and the text at this size and in this face, or at the table's own where
    /// there is none. A size or a face that moved makes every cell stale, so the layout after a theme change
    /// reads them all again.
    /// </summary>
    internal void DrawAt(int? rowHeight, int? pixelSize, IFontFace? face)
    {
        var height = rowHeight ?? _ownRowHeight;
        if (height != RowHeight)
        {
            RowHeight = height;
            MakeEverythingStale();
        }

        if (_cellText.DrawAt(pixelSize, face))
        {
            MakeEverythingStale();
        }

        foreach (var header in _headers)
        {
            header.DrawAt(pixelSize, face);
        }
    }

    /// <summary>Adds the headers and the text of every cell the last layout laid out.</summary>
    internal void WriteShownText(ShownText into, bool theStyleSizesIt)
    {
        foreach (var header in _headers)
        {
            header.WriteShownText(into, theStyleSizesIt);
        }

        foreach (var cell in Cells)
        {
            into.Add(TextOf(cell), _cellText.OwnPixelSize, theStyleSizesIt);
        }
    }
}
