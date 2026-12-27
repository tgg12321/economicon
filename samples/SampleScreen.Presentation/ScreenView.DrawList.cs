// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.UI;

namespace SampleScreen.Presentation;

public sealed partial class ScreenView
{
    // The most characters any one widget of the screen shows, which sizes the glyphs a frame may write. The
    // same stride a table or a list keeps per cell, which is the widest of them.
    private static int MostCharactersAWidgetShows => TableWidget.CharactersPerCell;

    // The most headers one strip of tabs on the screen shows, each of which is a quad and a run of its own.
    private const int MostHeadersAStripShows = 8;

    // The most quads one widget of the screen writes: a text field writes its face, its selection, its caret
    // and the box of what an input method is composing, which is the most any kind writes.
    private const int MostQuadsAWidgetWrites = 4;

    // The table's own shape as the layout file writes it: four columns, each with a header, and rows this
    // tall.
    private const int TableColumns = 4;

    private const int TableRowHeight = 56;

    /// <summary>
    /// Room for everything one frame of any screen of the load can write, so no frame grows a buffer. A
    /// widget writes a run of text and up to four quads of its own; a strip of tabs writes one more quad and
    /// one more run per header; a list writes one more quad and one more run per row it lays out, which is
    /// never more rows than the publication holds plus the part-row at each end. Counted at the most each can
    /// be rather than at what the screen holds now, so a widget a mod adds needs no new number here.
    /// </summary>
    /// <remarks>
    /// Every screen of the load is opened in this view on the way, because a button carries the screen it
    /// opens (<see cref="WidgetDef"/>): the screen a run opens on is not the only screen its frames write
    /// into this list, and the first frame after such a press would overflow a list sized for the screen it
    /// left. The view is left showing <paramref name="asked"/>, so a caller starts where it meant to.
    /// </remarks>
    /// <param name="screens">The screens the loaded packs published.</param>
    /// <param name="asked">The screen the view is to be left showing.</param>
    /// <param name="widthInPixels">How wide the picture being drawn is.</param>
    /// <param name="screenHeight">How tall the screen is in logical units, which is its rows.</param>
    /// <exception cref="ArgumentNullException"><paramref name="screens"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// A screen of the load cannot be opened at all, by the same message a press on its button would give.
    /// </exception>
    public UiDrawList ADrawList(
        ScreenLibrary screens, NamespacedId asked, int widthInPixels, int screenHeight)
    {
        ArgumentNullException.ThrowIfNull(screens);
        var rows = _lines + 2;

        // The table writes a background quad and a box a cell, and a run of text a cell, with a header of
        // each per column on top.
        var tableRows = MostTableRowsLaidOut(screenHeight);
        var cells = tableRows * TableColumns;
        var tableQuads = cells + tableRows + TableColumns;
        var tableRuns = cells + TableColumns;

        // Each chart writes a quad per grid line and a run per label, on both of its axes, with its plot's
        // own backing quad on top of those, and one polyline per series. A series is reduced to at most two
        // points for each pixel column of its plot, which is never wider than the whole picture.
        var most = this.TheMostAnyScreenOfTheLoadWrites(screens, asked);
        var chartLabels = most.Charts * 2 * ChartAxis.LargestTickCount;
        var slots = most.Widgets + MostHeadersAStripShows + rows + tableRuns + chartLabels;
        var quads = (most.Widgets * MostQuadsAWidgetWrites)
            + MostHeadersAStripShows + rows + tableQuads + chartLabels + most.Charts;
        return new UiDrawList(
            new DrawQuad[quads + 1],
            new DrawGlyphRun[slots],
            new LaidOutGlyph[slots * MostCharactersAWidgetShows],
            new DrawPolyline[most.Series],
            new Vector2[2 * most.Series * widthInPixels]);
    }

    // The most rows the table can lay out: as many as the whole screen holds at the table's row height, plus
    // the part-row at each end. Counted against the screen and not against the table's own box, so a mod
    // that makes the table taller needs no new number here, and against the screen's own logical height
    // rather than the 1080 the layout file is written in, because a scale below 1 gives the picture more
    // logical units than that and so more rows to lay out.
    private static int MostTableRowsLaidOut(int screenHeight) => (screenHeight / TableRowHeight) + 2;

    // The most widgets, line charts and series any screen the load published holds, which is the room a frame
    // can need. Each screen is opened once here, before the first frame, and the one asked for last.
    private (int Widgets, int Charts, int Series) TheMostAnyScreenOfTheLoadWrites(
        ScreenLibrary screens, NamespacedId asked)
    {
        var most = (Widgets: 0, Charts: 0, Series: 0);
        foreach (var screen in screens.Screens)
        {
            this.Open(screen.Id);
            var charts = this.TheChartsOf();
            most = (Math.Max(most.Widgets, this.Widgets),
                Math.Max(most.Charts, charts.Charts),
                Math.Max(most.Series, charts.Series));
        }

        this.Open(asked);
        return most;
    }

    // The line charts the screen now open holds and the series they draw between them, counted off the tree
    // rather than taken from the one chart and two series the base layout writes. A pack may patch a chart
    // with another series or declare a chart of its own, and the room its lines and its labels need is read
    // off the tree, as every other count above is.
    private (int Charts, int Series) TheChartsOf()
    {
        var tree = this.Tree;
        var lineChart = tree.KindFor(WidgetTree.LineChart);
        var charts = 0;
        var series = 0;
        for (var widget = 0; widget < tree.Count; widget++)
        {
            if (tree.KindOf(widget) != lineChart)
            {
                continue;
            }

            charts++;
            series += tree.StateOf<LineChartWidget>(widget).SeriesCount;
        }

        return (charts, series);
    }
}
