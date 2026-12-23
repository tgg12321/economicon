// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>What a table does about a click: a header sorts the table by its own column.</summary>
public sealed partial class TableWidget
{
    /// <summary>
    /// Answers a click at a point in the pixels of the last layout: a click on a header sorts by that column.
    /// </summary>
    internal void ClickedAt(WidgetTree tree, int xInPixels, int yInPixels) =>
        SortByTheHeaderAt(tree, xInPixels, yInPixels);
}
