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
    /// Lays the rows out this high and the text at this size, or at the table's own where a style sets
    /// neither. A size that moved makes every cell stale, so the layout after a theme change reads them all
    /// again at the new size.
    /// </summary>
    internal void DrawAt(int? rowHeight, int? pixelSize)
    {
        var height = rowHeight ?? _ownRowHeight;
        if (height != RowHeight)
        {
            RowHeight = height;
            MakeEverythingStale();
        }

        if (_cellText.DrawAt(pixelSize))
        {
            MakeEverythingStale();
        }

        foreach (var header in _headers)
        {
            header.DrawAt(pixelSize);
        }
    }
}
