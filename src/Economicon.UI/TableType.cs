// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>The <c>engine:table</c> kind: the rows of one <see cref="TableWidget"/>, laid out and drawn by it.</summary>
internal sealed class TableType() : WidgetType(WidgetTree.Table)
{
    protected internal override void LayOut(WidgetTree tree, int widget, LaidOutRect clip) =>
        tree.StateOf<TableWidget>(widget).LayOut(tree.RectangleOf(widget), clip);

    protected internal override void WriteDrawList(
        WidgetTree tree, int widget, UiDrawList list, WidgetLooks looks) =>
        tree.StateOf<TableWidget>(widget).WriteDrawList(list, looks.Table);

    // A click on a header sorts the table by that column, so the table answers the pointer rather than
    // letting the click fall through to the container behind it, wherever on the table it lands.
    protected internal override bool TakesPointer(WidgetTree tree, int widget) => true;

    protected internal override void Clicked(WidgetTree tree, int widget, PointerFrame frame) =>
        tree.StateOf<TableWidget>(widget).ClickedAt(tree, frame.XInPixels, frame.YInPixels);

    protected internal override bool StartLayout(WidgetTree tree, int widget)
    {
        var table = tree.StateOf<TableWidget>(widget);
        table.StartLayout();
        return table.MustLayOutAgain();
    }

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<TableWidget>(widget).MakeEverythingStale();
}
