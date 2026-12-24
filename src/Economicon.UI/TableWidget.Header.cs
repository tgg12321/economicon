// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// The strip of headers above a table's rows: one header per column, named by whoever built the table, and a
/// click on one of them sorts the table by that column.
/// </summary>
public sealed partial class TableWidget
{
    /// <summary>One label per column, or none at all for a table built without headers.</summary>
    private TextWidget[] _headers = [];
    private LaidOutRect[] _headerBoxes = [];

    /// <summary>
    /// How high the strip of headers is in logical units, which is a row's own height, or zero for a table
    /// built without headers. The rows start under it.
    /// </summary>
    public int HeaderHeight => _headers.Length == 0 ? 0 : RowHeight;

    /// <summary>
    /// How many columns show a header, which is every column of a table built with a header strip and none at
    /// all of one built without: only a header can be clicked, so only these columns can be sorted by hand.
    /// </summary>
    public int HeaderCount => _headers.Length;

    /// <summary>
    /// Where the last layout put one column's header, which is the column's own width across the top of the
    /// table. An empty rectangle before the table has been laid out, and for a table with no headers.
    /// </summary>
    /// <param name="column">A column of <see cref="Rows"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The source has no such column.</exception>
    public LaidOutRect HeaderOf(int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, _columnWidths.Length);
        return _headerBoxes.Length == 0 ? default : _headerBoxes[column];
    }

    private static void ThrowIfTheHeadersAreNotTheColumns(ReadOnlySpan<string> headers, int columnCount)
    {
        if (headers.Length == 0 || headers.Length == columnCount)
        {
            return;
        }

        throw new ArgumentException(
            string.Format(
                CultureInfo.InvariantCulture,
                "The table was given {0} headers for a source of {1} columns. A table has a header for every "
                    + "column or none at all.",
                headers.Length,
                columnCount),
            nameof(headers));
    }

    private void BuildTheHeaders(ReadOnlySpan<string> headers, IFontFace face, int pixelSize)
    {
        if (headers.Length == 0)
        {
            return;
        }

        _headers = new TextWidget[headers.Length];
        _headerBoxes = new LaidOutRect[headers.Length];
        for (var column = 0; column < headers.Length; column++)
        {
            _headers[column] = new TextWidget(headers[column], face, pixelSize);
        }
    }

    /// <summary>
    /// Places one header across each column at the top of <paramref name="area"/> and answers the box the
    /// rows are left with. A table no higher than its strip gives the strip what there is and shows no row:
    /// a table squeezed to nothing shows its headers cut off rather than rows above them.
    /// </summary>
    private LaidOutRect LayOutTheHeaders(LaidOutRect area)
    {
        if (_headers.Length == 0)
        {
            return area;
        }

        var height = Math.Min(HeaderHeight, area.Height);
        var x = area.X;
        for (var column = 0; column < _headers.Length; column++)
        {
            _headerBoxes[column] = new LaidOutRect(x, area.Y, _columnWidths[column], height);

            // A name wider than its column wraps inside it and is clipped, as a cell's value is.
            _headers[column].LayOut(_columnWidths[column]);
            x += _columnWidths[column];
        }

        return new LaidOutRect(area.X, area.Y + height, area.Width, area.Height - height);
    }

    /// <summary>Whether any header's name has moved since the last layout laid the strip out.</summary>
    private bool TheHeadersMustLayOutAgain()
    {
        foreach (var header in _headers)
        {
            if (header.Stale)
            {
                return true;
            }
        }

        return false;
    }

    private void MakeTheHeadersStale()
    {
        foreach (var header in _headers)
        {
            header.MakeStale();
        }
    }

    /// <summary>
    /// Sorts by the column whose header is drawn at a point in the pixels of the last layout, smallest first,
    /// and the other way round when the table is already sorted that column's way. Answers whether the point
    /// was on a header at all; it is not for a click on the rows under the strip.
    /// </summary>
    private bool SortByTheHeaderAt(WidgetTree tree, int xInPixels, int yInPixels)
    {
        for (var column = 0; column < _headerBoxes.Length; column++)
        {
            if (!tree.PixelsOf(_headerBoxes[column]).Contains(xInPixels, yInPixels))
            {
                continue;
            }

            // The click leaves the keyboard on the header it landed on, so activating sorts the same column
            // the other way round, as a second click would.
            SortByTheHeader(column);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Sorts by one column, smallest first, and the other way round when the table is already sorted that
    /// column's way, which is what both a click on its header and activating the keyboard's header do. The
    /// keyboard is left on that header, so the next activation turns the same column round.
    /// </summary>
    private void SortByTheHeader(int column)
    {
        var alreadySmallestFirst = column == SortedColumn && SortedDirection == SortDirection.Ascending;
        HeaderIsFocused = true;
        FocusedColumn = column;
        SortBy(column, alreadySmallestFirst ? SortDirection.Descending : SortDirection.Ascending);
    }

    /// <summary>How many glyphs every header's name comes to, which is what a frame needs room for.</summary>
    private int HeaderGlyphCount()
    {
        var glyphs = 0;
        foreach (var header in _headers)
        {
            glyphs += header.LaidOut.GlyphCount;
        }

        return glyphs;
    }

    /// <summary>
    /// Writes every header's own fill, the one of the sorted column in its own colour, then the names over
    /// them, so a drawer has the quads of the strip together.
    /// </summary>
    private void WriteTheHeaders(UiDrawList list, TableTints tints)
    {
        for (var column = 0; column < _headerBoxes.Length; column++)
        {
            list.AddQuad(
                _headerBoxes[column], column == SortedColumn ? tints.SortedHeader : tints.Header);
        }

        for (var column = 0; column < _headers.Length; column++)
        {
            var glyphs = _headers[column].Glyphs;
            if (glyphs.Length > 0)
            {
                list.AddGlyphRun(_headerBoxes[column], _headers[column].PixelSize, tints.Text, glyphs);
            }
        }
    }
}
