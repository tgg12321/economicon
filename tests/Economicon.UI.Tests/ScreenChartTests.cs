// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Charts built from a layout file (goal work/m5-layout-files, T11): a line chart's series and a bar chart's
/// list and column are named in the file and bound through the same <see cref="BoundValues{TView}"/> a chart
/// written in code binds through, and the colours they are drawn in are written beside them or left to the
/// theme.
/// </summary>
public class ScreenChartTests
{
    private const int PixelSize = 13;

    private const string Screen = "testpack.screens:main";

    private const string View = ScreenPacks.View;

    private const int PointsHeld = 16;

    private const int ScreenWidth = 128;

    private const int ScreenHeight = 96;

    private static readonly Rgba Ink = new(0, 200, 0, 255);

    /// <summary>The accent of the theme's line chart style, which a series written with no colour takes.</summary>
    private static readonly Rgba Accent = new(200, 20, 0, 255);

    // A line chart of two series - one over a whole-number property, one over a fixed-point property - and a
    // bar chart over the second column of a list property, which is every way a file writes a chart.
    private const string AChartedScreen = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:warmth-over-time",
            "screen": "testpack.screens:main", "kind": "engine:line-chart",
            "pointsHeld": { "points": 16 },
            "series": [
              { "binding": "Warmth", "colour": "#00c800" },
              { "binding": "average" }
            ] },
          { "type": "engine:widget", "id": "testpack.screens:degrees-by-station",
            "screen": "testpack.screens:main", "kind": "engine:bar-chart",
            "binding": "Readings", "column": { "index": 1 }, "colour": "#00c800" }
        ]
        """;

    [Test]
    public void Build_APackWritingALineChartOfTwoSeries_RecordsBothPropertiesAsPublicationsArrive()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, AChartedScreen);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(
            tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view, out var bound));
        var chart = tree.StateOf<LineChartWidget>(tree.ChildOf(WidgetTree.Root, 0));

        view.Warmth = 21;
        view.Mean = Fixed64.One * 3;
        bound.Refresh(tick: 4);

        Assert.Multiple(() =>
        {
            Assert.That(chart.SeriesCount, Is.EqualTo(2), "one series for each the file wrote, in file order");
            Assert.That(PointsOf(chart.SeriesAt(0)), Is.EqualTo(new[] { new ChartPoint(4, 21) }));
            Assert.That(PointsOf(chart.SeriesAt(1)), Is.EqualTo(new[] { new ChartPoint(4, 3) }));
            Assert.That(
                chart.SeriesAt(0).Capacity,
                Is.EqualTo(PointsHeld),
                "the history is as long as the file said, which is what a chart's own code is given");
            Assert.That(chart.ColourOf(0), Is.EqualTo(Ink), "the colour written beside the series");
        });
    }

    /// <summary>
    /// A series written with no binding is one whose points the game appends itself, through
    /// <see cref="ChartSeries.Fill"/> or <see cref="ChartSeries.AppendIfNewer"/>: the tools' metric plots
    /// draw a history a state query answered, which is of ticks a publication never carried
    /// (work/m5-inspector-profiler/goal.md, <i>Plots</i>). It follows no property, so a publication in which
    /// everything moved leaves it exactly as the game filled it.
    /// </summary>
    [Test]
    public void Build_ASeriesWrittenWithNoBinding_FollowsNoPropertyAndHoldsWhatTheGameFilledItWith()
    {
        const string Filled = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:filled",
                "screen": "testpack.screens:main", "kind": "engine:line-chart",
                "pointsHeld": { "points": 16 },
                "series": [ { "colour": "#00c800" } ] }
            ]
            """;
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, Filled);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(
            tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view, out var bound));
        var chart = tree.StateOf<LineChartWidget>(tree.ChildOf(WidgetTree.Root, 0));
        chart.SeriesAt(0).Fill([new ChartPoint(2, 5), new ChartPoint(9, 8)]);

        view.Warmth = 21;
        view.Mean = Fixed64.One * 3;
        bound.Refresh(tick: 4);

        Assert.Multiple(() =>
        {
            Assert.That(
                PointsOf(chart.SeriesAt(0)),
                Is.EqualTo(new[] { new ChartPoint(2, 5), new ChartPoint(9, 8) }),
                "a refresh appends nothing to a series that follows no property");
            Assert.That(chart.ColourOf(0), Is.EqualTo(Ink), "the colour written beside the series");
        });
    }

    [Test]
    public void Build_APackWritingABarChartOverAListProperty_StandsOneBarForEachRowOfTheColumnItNames()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        view.Readings.Take([Degrees(7, 3), Degrees(8, 1), Degrees(9, 2)]);
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, AChartedScreen);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();

        screens.Open(
            tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view, out _));

        var chart = tree.StateOf<BarChartWidget>(tree.ChildOf(WidgetTree.Root, 1));
        Assert.Multiple(() =>
        {
            Assert.That(chart.BarCount, Is.EqualTo(3));
            Assert.That(
                BarsOf(chart),
                Is.EqualTo(new double[] { 3, 1, 2 }),
                "the degrees column the file named, not the station column beside it");
            Assert.That(chart.Colour, Is.EqualTo(Ink));
        });
    }

    /// <summary>
    /// A colour left out of the file is the accent of the chart's own resolved style, read as the frame is
    /// written, so a theme that changed reaches a series in the same frame it reaches the plot behind it.
    /// </summary>
    [Test]
    public void Build_AChartWrittenWithNoColour_DrawsItInTheAccentOfTheThemesStyleForItsKind()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, AChartedScreen);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(
            tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(new WarmthView(), out _));
        var chart = tree.StateOf<LineChartWidget>(tree.ChildOf(WidgetTree.Root, 0));
        WriteAFrame(tree);

        Assert.That(
            chart.ColourOf(1),
            Is.EqualTo(NeutralLook.PlotInk),
            "a screen with no theme draws the colourless series in the engine's neutral ink");

        tree.Restyle(Themes.Resolved(Themes.Style(WidgetTree.LineChart, """
            "accent": "#c81400"
            """)));
        WriteAFrame(tree);

        Assert.Multiple(() =>
        {
            Assert.That(chart.ColourOf(1), Is.EqualTo(Accent), "and the theme's accent once one is given");
            Assert.That(chart.ColourOf(0), Is.EqualTo(Ink), "while the series the file coloured keeps its own");
        });
    }

    /// <summary>
    /// A note a file writes about a chart is the chart's own note: the tooltip kind tells the widget it
    /// belongs to that it has one, so a chart on a screen no C# built answers the pointer with the reading
    /// under it. A chart whose note only code could hand it is one no mod can put a readable chart on a
    /// screen with (.claude/rules/moddability.md).
    /// </summary>
    [Test]
    public void Build_APackWritingANoteAboutALineChart_FillsItWithTheReadingThePointerRestsOn()
    {
        const string ANotedChart = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:warmth-over-time",
                "screen": "testpack.screens:main", "kind": "engine:line-chart",
                "pointsHeld": { "points": 16 },
                "width": { "pixels": 128 }, "height": { "pixels": 96 },
                "series": [ { "binding": "Warmth", "colour": "#00c800" } ] },
              { "type": "engine:widget", "id": "testpack.screens:reading",
                "screen": "testpack.screens:main", "kind": "engine:tooltip",
                "belongsTo": "testpack.screens:warmth-over-time",
                "text": "", "widestLine": { "pixels": 120 } }
            ]
            """;
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ANotedChart);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(
            tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view, out var bound));
        var note = tree.StateOf<TooltipWidget>(tree.WidgetOf("testpack.screens:reading"));
        view.Warmth = 21;
        bound.Refresh(tick: 4);
        WriteAFrame(tree);

        var refusal = tree.PointAt("testpack.screens:warmth-over-time", atMilliseconds: 0);

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None), "a chart with a note answers the pointer");
            Assert.That(note.Text.Text, Is.EqualTo("4: 21"), "the tick and the reading the series recorded");
        });
    }

    /// <summary>The same for the other kind of chart, whose note says the value of the bar under the pointer.</summary>
    [Test]
    public void Build_APackWritingANoteAboutABarChart_FillsItWithTheBarThePointerRestsOn()
    {
        const string ANotedChart = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:degrees-by-station",
                "screen": "testpack.screens:main", "kind": "engine:bar-chart",
                "binding": "Readings", "column": { "index": 1 }, "colour": "#00c800",
                "width": { "pixels": 128 }, "height": { "pixels": 96 } },
              { "type": "engine:widget", "id": "testpack.screens:reading",
                "screen": "testpack.screens:main", "kind": "engine:tooltip",
                "belongsTo": "testpack.screens:degrees-by-station",
                "text": "", "widestLine": { "pixels": 120 } }
            ]
            """;
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        view.Readings.Take([Degrees(7, 3), Degrees(8, 1), Degrees(9, 2)]);
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ANotedChart);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(
            tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view, out _));
        var note = tree.StateOf<TooltipWidget>(tree.WidgetOf("testpack.screens:reading"));
        WriteAFrame(tree);

        var refusal = tree.PointAt("testpack.screens:degrees-by-station", atMilliseconds: 0);

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None), "a chart with a note answers the pointer");
            Assert.That(note.Text.Text, Is.EqualTo("3"), "the bar standing where the pointer was put");
        });
    }

    [Test]
    public void Load_ALineChartWithNoSeriesAndNoHistory_ReportsBothOfThemAtTheirOwnWidget()
    {
        const string Empty = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:nothing",
                "screen": "testpack.screens:main", "kind": "engine:line-chart" }
            ]
            """;
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());

        var load = ScreenPacks.Written(screens, folder, Empty);

        Assert.Multiple(() =>
        {
            Assert.That(Kinds(load), Is.EqualTo(new[] { ContentErrorKind.MissingField, ContentErrorKind.MissingField }));
            Assert.That(Faults(load), Does.Contain("series").And.Contain("pointsHeld"));
            Assert.That(load.Errors[0].Where.ToString(), Does.Contain("defs/screens.json"));
        });
    }

    [Test]
    public void Load_ABarChartWithNoListAndNoColumn_ReportsBothOfThemAtTheirOwnWidget()
    {
        const string Empty = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:nothing",
                "screen": "testpack.screens:main", "kind": "engine:bar-chart" }
            ]
            """;
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());

        var load = ScreenPacks.Written(screens, folder, Empty);

        Assert.Multiple(() =>
        {
            Assert.That(Kinds(load), Is.EqualTo(new[] { ContentErrorKind.MissingField, ContentErrorKind.MissingField }));
            Assert.That(Faults(load), Does.Contain("binding").And.Contain("column"));
        });
    }

    /// <summary>
    /// Every fault of one pack in one run (goal.md, <i>Done when</i>, "Mistakes are caught at load"): an
    /// unknown series binding, a series over a property holding no number, a bar chart over a column its rows
    /// have not, and two colours that are no colours, all reported together.
    /// </summary>
    [Test]
    public void Load_APackWhoseChartsAreWrongInFiveWays_ReportsAllFiveOfThemInOneRun()
    {
        const string Wrong = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:lines",
                "screen": "testpack.screens:main", "kind": "engine:line-chart",
                "pointsHeld": { "points": 8 },
                "series": [ { "binding": "Nothing" }, { "binding": "Place" } ] },
              { "type": "engine:widget", "id": "testpack.screens:scarlet",
                "screen": "testpack.screens:main", "kind": "engine:line-chart",
                "pointsHeld": { "points": 8 },
                "series": [ { "binding": "Warmth", "colour": "scarlet" } ] },
              { "type": "engine:widget", "id": "testpack.screens:bars",
                "screen": "testpack.screens:main", "kind": "engine:bar-chart",
                "binding": "Stations", "column": { "index": 1 } },
              { "type": "engine:widget", "id": "testpack.screens:green-bars",
                "screen": "testpack.screens:main", "kind": "engine:bar-chart",
                "binding": "Stations", "column": { "index": 0 }, "colour": "#gg0000" }
            ]
            """;
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());

        var load = ScreenPacks.Written(screens, folder, Wrong);

        Assert.Multiple(() =>
        {
            Assert.That(
                Kinds(load),
                Is.EquivalentTo(new[]
                {
                    ContentErrorKind.WrongFieldType,
                    ContentErrorKind.WrongFieldType,
                    ContentErrorKind.UnknownBinding,
                    ContentErrorKind.BindingOfAnotherKind,
                    ContentErrorKind.BindingOfAnotherKind,
                }));
            Assert.That(Faults(load), Does.Contain("Nothing").And.Contain("scarlet").And.Contain("#gg0000"));
            Assert.That(Faults(load), Does.Contain("rows of 1"), "the column the station rows have not");
        });
    }

    private static ScreenBindings Bound(WarmthView view, out BoundValues<WarmthView> bound)
    {
        bound = new BoundValues<WarmthView>(view);
        return ScreenBindings.Of(
            ViewModelType.Of<WarmthView>(new NamespacedId(View)),
            bound,
            text: view.Text,
            truth: view.Truth,
            rows: view.Rows,
            gives: view.Give,
            whole: view.Whole,
            point: view.FixedPoint);
    }

    private static void WriteAFrame(WidgetTree tree)
    {
        var list = new UiDrawList(
            new DrawQuad[256],
            new DrawGlyphRun[64],
            new LaidOutGlyph[4096],
            new DrawPolyline[8],
            new Vector2[1024]);
        tree.LayOut(ScreenWidth, ScreenHeight);
        list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
        tree.WriteDrawList(list);
    }

    private static Reading Degrees(long station, int degrees) =>
        new() { Entity = station, Degrees = degrees };

    private static double[] BarsOf(BarChartWidget chart)
    {
        var bars = new double[chart.BarCount];
        for (var bar = 0; bar < bars.Length; bar++)
        {
            bars[bar] = chart.ValueOf(bar);
        }

        return bars;
    }

    private static ContentErrorKind[] Kinds(ContentLoad load) =>
        [.. load.Errors.Select(fault => fault.Kind)];

    private static ChartPoint[] PointsOf(ChartSeries series)
    {
        var points = new ChartPoint[series.PointsHeld];
        series.CopyPointsTo(points);
        return points;
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.Message));
}
