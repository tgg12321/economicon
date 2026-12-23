// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The <c>engine:bar-chart</c> kind: one <see cref="BarChartWidget"/>, which works its plot, its axes and one
/// bar a value out from the box the layout gave it as it is written into the draw list.
/// </summary>
internal sealed class BarChartType() : WidgetType(WidgetTree.BarChart)
{
    // A chart is a leaf that takes the box its container gives it: there is nothing of it to lay out, and no
    // glyph run is laid out again until it draws.
    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip) => 0;

    protected internal override void WriteDrawList(
        WidgetTree tree, int widget, UiDrawList list, WidgetLooks looks)
    {
        ArgumentNullException.ThrowIfNull(tree);
        tree.StateOf<BarChartWidget>(widget).WriteDrawList(
            list, tree.ScaleOfTheLastLayout, tree.RectangleOf(widget), tree.ClipOf(widget));
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;
}
