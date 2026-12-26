// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Where a chart's colours come from (goal work/m5-themes-text, T14): the plot, the grid and the axis labels
/// are the resolved style of the chart's own kind and style class, a colour the screen's code set on the
/// chart itself stands over the theme's, and a screen with no theme is the engine's neutral look again.
/// </summary>
internal sealed class ChartStylingTests
{
    private const int PixelSize = 4;
    private const int Capacity = 64;
    private const int ScreenWidth = 64;
    private const int ScreenHeight = 44;
    private const int NoteDelay = 100;

    /// <summary>The geometry both charts are drawn with, which no theme sets: only colours are themed.</summary>
    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        LineWidth = 2,
        GridWidth = 1,
        LabelGap = 2,
        ValueGutter = 20,
        TickGutter = 12,
        TargetTicks = 2,
    };

    private static readonly Rgba SeriesInk = new(200, 0, 0, 255);

    /// <summary>The three colours the theme gives a chart, which nothing else in a frame is drawn in.</summary>
    private static readonly Rgba ThemedPlot = new(10, 20, 30, 255);

    private static readonly Rgba ThemedGrid = new(40, 50, 60, 255);

    private static readonly Rgba ThemedLabels = new(70, 80, 90, 255);

    /// <summary>The same three for the bar chart kind, so a chart drawn from the wrong style shows.</summary>
    private static readonly Rgba ThemedBarPlot = new(11, 21, 31, 255);

    private static readonly Rgba ThemedBarGrid = new(41, 51, 61, 255);

    private static readonly Rgba ThemedBarLabels = new(71, 81, 91, 255);

    private LineChartWidget _chart = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;

    /// <summary>Where the plot sits once the gutters are taken off the whole screen.</summary>
    private static LaidOutRect Plot =>
        new(Style.ValueGutter, 0, ScreenWidth - Style.ValueGutter, ScreenHeight - Style.TickGutter);

    /// <summary>A theme styling both chart kinds, each in three colours of its own.</summary>
    private static ResolvedTheme Charted => Themes.Resolved(
        Themes.Style(
            WidgetTree.LineChart,
            """
            "background": "#0a141e",
            "grid": "#28323c",
            "foreground": "#46505a"
            """),
        Themes.Style(
            WidgetTree.BarChart,
            """
            "background": "#0b151f",
            "grid": "#29333d",
            "foreground": "#47515b"
            """));

    [SetUp]
    public void SetUp()
    {
        _chart = new LineChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        _tree = new WidgetTree();
        _list = NewList();
    }

    [Test]
    public void WriteDrawList_ALineChartOfAThemeThatStylesIt_DrawsItsPlotGridAndLabelsInThatThemesColours()
    {
        _tree.Restyle(Charted);
        Trees.WithChart(_tree, _chart);
        ARisingSeries();

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(ThemedPlot), "the plot behind everything");
            Assert.That(
                _list.Quads[1..].ToArray().Select(quad => quad.Tint),
                Is.All.EqualTo(ThemedGrid),
                "every quad after the plot is a grid line");
            Assert.That(
                _list.GlyphRuns.ToArray().Select(run => run.Tint),
                Is.All.EqualTo(ThemedLabels),
                "every glyph run is an axis label");
            Assert.That(_list.GlyphRuns.Length, Is.GreaterThanOrEqualTo(2), "the axes kept their labels");
        });
    }

    [Test]
    public void WriteDrawList_ABarChartOfAThemeThatStylesIt_DrawsItsPlotGridAndLabelsInThatThemesColours()
    {
        var bars = new BarChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        bars.Show([1, 2, 3, 4], SeriesInk);
        _tree.Restyle(Charted);
        Trees.WithBarChart(_tree, bars);

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(ThemedBarPlot), "the plot behind everything");
            Assert.That(
                _list.Quads.ToArray().Select(quad => quad.Tint),
                Has.Some.EqualTo(ThemedBarGrid),
                "the grid lines over it");
            Assert.That(
                _list.GlyphRuns.ToArray().Select(run => run.Tint),
                Is.All.EqualTo(ThemedBarLabels),
                "every glyph run is an axis label");
        });
    }

    [Test]
    public void WriteDrawList_AChartWhoseOwnStyleSetsThoseColours_KeepsThemOverTheThemes()
    {
        var own = new Rgba(1, 2, 3, 255);
        _chart.Style = Style with { PlotBackground = own, Grid = own, Labels = own };
        _tree.Restyle(Charted);
        Trees.WithChart(_tree, _chart);
        ARisingSeries();

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads.ToArray().Select(quad => quad.Tint), Is.All.EqualTo(own));
            Assert.That(_list.GlyphRuns.ToArray().Select(run => run.Tint), Is.All.EqualTo(own));
        });
    }

    [Test]
    public void WriteDrawList_AChartCarryingAStyleClass_TakesThatClassesColoursOverItsKinds()
    {
        var themed = Themes.Resolved(
            Themes.Style(
                WidgetTree.LineChart,
                """
                "background": "#0a141e",
                "grid": "#28323c",
                "foreground": "#46505a"
                """),
            Themes.Style(WidgetTree.LineChart, "\"grid\": \"#ff00ff\"", "faint"));
        _tree.Restyle(themed);
        _tree.Add(
            Trees.BodyUnderTheRoot(_tree),
            _tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Grow = 1 },
            _chart,
            styleClass: "faint");
        ARisingSeries();

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(ThemedPlot), "the kind under the class");
            Assert.That(
                _list.Quads[1..].ToArray().Select(quad => quad.Tint),
                Is.All.EqualTo(new Rgba(255, 0, 255, 255)),
                "the grid the class sets");
            Assert.That(
                _list.GlyphRuns.ToArray().Select(run => run.Tint),
                Is.All.EqualTo(ThemedLabels),
                "the labels of the kind under it");
        });
    }

    [Test]
    public void WriteDrawList_AChartOfAScreenWithNoTheme_DrawsItInTheEnginesNeutralLook()
    {
        Trees.WithChart(_tree, _chart);
        ARisingSeries();

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(NeutralLook.PlotBackground));
            Assert.That(
                _list.Quads[1..].ToArray().Select(quad => quad.Tint),
                Is.All.EqualTo(NeutralLook.PlotGrid));
            Assert.That(
                _list.GlyphRuns.ToArray().Select(run => run.Tint),
                Is.All.EqualTo(NeutralLook.PlotLabels));
        });
    }

    [Test]
    public void Restyle_AThemeChangedWhileAChartsNoteIsOpen_DrawsBothInTheNewThemeAndKeepsThePoints()
    {
        var note = new TooltipWidget(string.Empty, new FixedAdvanceFontFace(), PixelSize, 200, default);
        _chart.Note = note;
        _tree.Restyle(Charted);
        var widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Width = ScreenWidth, Height = ScreenHeight },
            _chart);
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Tooltip), new WidgetLayout(), note);
        note.Owner = _tree.HandleOf(widget);
        ARisingSeries();
        WriteAFrame();
        PointAtThePlot(0);
        PointAtThePlot(NoteDelay);
        WriteAFrame();
        var pointsBefore = _chart.Report.PointsDrawn;
        var noted = note.Text.Text;

        _tree.Restyle(Dark);
        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(pointsBefore, Is.GreaterThan(0), "the chart had drawn its series before the switch");
            Assert.That(noted, Is.Not.Empty, "the note was open before the switch");
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(DarkPlot), "the chart in the new theme");
            Assert.That(
                _list.Quads.ToArray().Select(quad => quad.Tint),
                Has.Some.EqualTo(DarkNote),
                "the note in the new theme, in the same frame");
            Assert.That(
                _chart.Report.PointsDrawn, Is.EqualTo(pointsBefore), "the series kept every point it held");
            Assert.That(note.Text.Text, Is.EqualTo(noted), "and the note still says the same reading");
        });
    }

    /// <summary>The fill the second theme gives the plot, and the one it gives the note over it.</summary>
    private static Rgba DarkPlot => new(100, 110, 120, 255);

    private static Rgba DarkNote => new(130, 140, 150, 255);

    /// <summary>A second theme, styling the chart and the note it opens in colours of its own.</summary>
    private static ResolvedTheme Dark => Themes.Resolved(
        Themes.Style(
            WidgetTree.LineChart,
            """
            "background": "#646e78",
            "grid": "#28323c",
            "foreground": "#46505a"
            """),
        Themes.Style(
            WidgetTree.Tooltip,
            $$"""
            "background": "#828c96",
            "foreground": "#46505a",
            "delay": { "milliseconds": {{NoteDelay}} }
            """));

    private static UiDrawList NewList() => new(
        new DrawQuad[64],
        new DrawGlyphRun[64],
        new LaidOutGlyph[4096],
        new DrawPolyline[8],
        new Vector2[1024]);

    private void ARisingSeries()
    {
        var rising = new ChartSeries(Capacity, Plot.Width);
        for (var tick = 0L; tick < 10; tick++)
        {
            rising.Append(tick, tick);
        }

        _chart.Add(rising, SeriesInk);
    }

    private void PointAtThePlot(long atMilliseconds) =>
        _tree.ReportPointer(
            new PointerFrame(Plot.X + 1, ScreenHeight / 2) { AtMilliseconds = atMilliseconds });

    private void WriteAFrame()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
        _tree.WriteDrawList(_list);
    }
}
