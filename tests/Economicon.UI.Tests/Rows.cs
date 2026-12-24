// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;

namespace Economicon.UI.Tests;

/// <summary>
/// The rows one widget of a copied screen carries, written as <c>&lt;source row&gt;:&lt;cell&gt;,&lt;cell&gt;</c>
/// in the order the copy holds them. A reader of the copy, not of the widget.
/// </summary>
internal static class Rows
{
    internal static string Of(ScreenCopy copy, int widget)
    {
        var written = new StringBuilder();
        for (var row = 0; row < copy.RowsHeldOf(widget); row++)
        {
            written
                .Append(row == 0 ? string.Empty : " ")
                .Append(copy.RowNumberOf(widget, row).ToString(CultureInfo.InvariantCulture))
                .Append(':');
            for (var column = 0; column < copy.ColumnCountOf(widget); column++)
            {
                written.Append(column == 0 ? string.Empty : ",").Append(copy.CellOf(widget, row, column));
            }
        }

        return written.ToString();
    }
}
