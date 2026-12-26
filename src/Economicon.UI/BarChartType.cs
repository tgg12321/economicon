// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The <c>engine:bar-chart</c> kind: one <see cref="BarChartWidget"/>, which works its plot, its axes and one
/// bar a value out from the box the layout gave it as it is written into the draw list.
/// </summary>
internal sealed partial class BarChartType() : WidgetType(WidgetTree.BarChart)
{
    // A chart is a leaf that takes the box its container gives it: there is nothing of it to lay out, and no
    // glyph run is laid out again until it draws.
    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip) => 0;

    protected internal override void WriteShownText(WidgetTree tree, int widget, ShownText into) =>
        tree.StateOf<BarChartWidget>(widget).WriteShownText(into);

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var chart = tree.StateOf<BarChartWidget>(widget);
        chart.ThemedBy(tree.StyleOf(widget), tree.Face);
        chart.WriteDrawList(
            list, tree.ScaleOfTheLastLayout, tree.RectangleOf(widget), tree.ClipOf(widget));
    }

    // A chart answers the pointer only to fill its note with the value under it: one that was given no note,
    // or has drawn nothing yet, leaves the pointer to whatever is behind it.
    /// <summary>Reports how many bars the chart holds, one a row of the list it shows.</summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state) =>
        state.Write("bars", tree.StateOf<BarChartWidget>(widget).BarCount);

    protected internal override bool TakesPointer(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);
        return tree.StateOf<BarChartWidget>(widget).AnswersThePointer;
    }

    protected internal override void Noted(WidgetTree tree, int widget, TooltipWidget note)
    {
        ArgumentNullException.ThrowIfNull(tree);
        tree.StateOf<BarChartWidget>(widget).Note = note;
    }

    protected internal override void Hovered(WidgetTree tree, int widget, PointerFrame frame)
    {
        ArgumentNullException.ThrowIfNull(tree);
        tree.StateOf<BarChartWidget>(widget).NoteTheBarUnder(
            frame.XInPixels, tree.ScaleOfTheLastLayout, tree.RectangleOf(widget));
    }

    // The note belongs to the chart's widget, and it is told so at every layout rather than by whoever built
    // the screen: a screen rebuilt hands the chart another widget, and a note of the wrong one never opens.
    protected internal override bool StartLayout(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var chart = tree.StateOf<BarChartWidget>(widget);
        if (chart.Note is not null)
        {
            chart.Note.Owner = tree.HandleOf(widget);
        }

        return false;
    }
}
