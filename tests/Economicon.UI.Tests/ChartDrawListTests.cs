// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a line chart writes into a draw list: the plot and its grid as quads, every series as a line of its
/// own colour and width over them, and the axis labels as glyph runs over those, with the series cut to the
/// plot so no part of one reaches the labels beside it.
/// </summary>
internal sealed class ChartDrawListTests
{
    private const int PixelSize = 4;
    private const int Capacity = 64;
    private const int ScreenWidth = 64;
    private const int ScreenHeight = 44;

    // The clip the chart's quads and labels are written under: the whole screen the tree was laid out in.
    private const int TheFrame = 0;

    /// <summary>The clip its series are written under, which is the plot.</summary>
    private const int ThePlot = 1;

    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        PlotBackground = new Rgba(10, 10, 10, 255),
        Grid = new Rgba(20, 20, 20, 255),
        Labels = new Rgba(30, 30, 30, 255),
        LineWidth = 2,
        GridWidth = 1,
        LabelGap = 2,
        ValueGutter = 20,
        TickGutter = 12,
        TargetTicks = 2,
    };

    private static readonly Rgba Rising = new(200, 0, 0, 255);
    private static readonly Rgba Falling = new(0, 200, 0, 255);

    private LineChartWidget _chart = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;

    /// <summary>Where the plot sits once the gutters are taken off the whole screen.</summary>
    private static LaidOutRect Plot =>
        new(Style.ValueGutter, 0, ScreenWidth - Style.ValueGutter, ScreenHeight - Style.TickGutter);

    [SetUp]
    public void SetUp()
    {
        _chart = new LineChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        _tree = new WidgetTree();
        Trees.WithChart(_tree, _chart);
        _list = new UiDrawList(
            new DrawQuad[64],
            new DrawGlyphRun[64],
            new LaidOutGlyph[4096],
            new DrawPolyline[8],
            new Vector2[1024]);
    }

    [Test]
    public void WriteDrawList_AChartOfTwoSeries_WritesThePlotThenItsGridThenTheLinesThenTheLabels()
    {
        TwoSeries();

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0], Is.EqualTo(
                new DrawQuad(Plot, Style.PlotBackground, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen)));
            Assert.That(
                _list.Quads[1..].ToArray().Select(quad => quad.Tint),
                Is.All.EqualTo(Style.Grid),
                "every quad after the plot is a grid line");
            Assert.That(_list.Polylines.Length, Is.EqualTo(2), "one line per series");
            Assert.That(
                _list.GlyphRuns.ToArray().Select(run => run.Tint),
                Is.All.EqualTo(Style.Labels),
                "every glyph run is an axis label");
            Assert.That(_list.GlyphRuns.Length, Is.GreaterThanOrEqualTo(4), "both axes keep their labels");
        });
    }

    [Test]
    public void WriteDrawList_AChartOfTwoSeries_DrawsEachInItsOwnColourAtTheStylesWidth()
    {
        TwoSeries();

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Polylines[0].Tint, Is.EqualTo(Rising));
            Assert.That(_list.Polylines[1].Tint, Is.EqualTo(Falling));
            Assert.That(
                _list.Polylines.ToArray().Select(line => line.Width), Is.All.EqualTo((float)Style.LineWidth));
        });
    }

    [Test]
    public void WriteDrawList_AChartOfTwoSeries_PutsEveryPointInThePlotWithTimeRunningRight()
    {
        TwoSeries();

        WriteAFrame();

        var points = PointsOf(0);
        Assert.Multiple(() =>
        {
            Assert.That(points.Select(point => point.X), Is.Ordered, "time runs left to right");
            Assert.That(
                points.Select(point => (int)point.X),
                Is.All.InRange(Plot.X, Plot.X + Plot.Width - 1),
                "no point is outside the plot across");
            Assert.That(
                points.Select(point => (int)point.Y),
                Is.All.InRange(Plot.Y, Plot.Y + Plot.Height - 1),
                "no point is outside the plot up and down");
        });
    }

    [Test]
    public void WriteDrawList_ARisingAndAFallingSeries_DrawThemAsMirrorImages()
    {
        TwoSeries();

        WriteAFrame();

        var rising = PointsOf(0);
        var falling = PointsOf(1);
        Assert.Multiple(() =>
        {
            // Up the screen is down in y, so the rising series ends above where it started.
            Assert.That(rising[^1].Y, Is.LessThan(rising[0].Y));
            Assert.That(falling[^1].Y, Is.GreaterThan(falling[0].Y));
            Assert.That(rising[0].Y, Is.EqualTo(falling[^1].Y), "both span the same value range");
            Assert.That(rising[^1].Y, Is.EqualTo(falling[0].Y));
        });
    }

    [Test]
    public void WriteDrawList_ASeriesThatNeverChanged_DrawsItFlat()
    {
        var series = new ChartSeries(Capacity, Plot.Width);
        for (var tick = 0L; tick < 10; tick++)
        {
            series.Append(tick, 7);
        }

        _chart.Add(series, Rising);

        WriteAFrame();

        Assert.That(PointsOf(0).Select(point => point.Y).Distinct().Count(), Is.EqualTo(1));
    }

    [Test]
    public void WriteDrawList_ASeriesOfOnePoint_DrawsASegmentWithBothEndsOnIt()
    {
        var series = new ChartSeries(Capacity, Plot.Width);
        series.Append(4, 9);
        _chart.Add(series, Rising);

        WriteAFrame();

        var points = PointsOf(0);
        Assert.Multiple(() =>
        {
            Assert.That(points, Has.Length.EqualTo(2));
            Assert.That(points[0], Is.EqualTo(points[1]));
            Assert.That(_chart.Report.Segments, Is.EqualTo(1));
        });
    }

    [Test]
    public void WriteDrawList_AChartWithNoPointsYet_WritesItsPlotAndNothingElse()
    {
        _chart.Add(new ChartSeries(Capacity, Plot.Width), Rising);

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads.ToArray(), Is.EqualTo(new[]
            {
                new DrawQuad(Plot, Style.PlotBackground, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            }));
            Assert.That(_list.Polylines.Length, Is.Zero);
            Assert.That(_list.GlyphRuns.Length, Is.Zero);
            Assert.That(_chart.Report, Is.EqualTo(new ChartReport(0, 0, 0, 0)));
        });
    }

    [Test]
    public void WriteDrawList_AChartOfTwoSeries_CutsTheLinesToThePlotAndNothingElse()
    {
        TwoSeries();

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Clips[ThePlot], Is.EqualTo(Plot));
            Assert.That(_list.Polylines.ToArray().Select(line => line.Clip), Is.All.EqualTo(ThePlot));
            Assert.That(_list.Quads.ToArray().Select(quad => quad.Clip), Is.All.EqualTo(TheFrame));
            Assert.That(_list.GlyphRuns.ToArray().Select(run => run.Clip), Is.All.EqualTo(TheFrame));
        });
    }

    [Test]
    public void WriteDrawList_AGridLine_SpansThePlotAcrossOrUp()
    {
        TwoSeries();

        WriteAFrame();

        var grid = _list.Quads[1..].ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(
                grid.Where(quad => quad.Rectangle.Width == Plot.Width),
                Is.Not.Empty,
                "the value axis draws a line across the plot");
            Assert.That(
                grid.Where(quad => quad.Rectangle.Height == Plot.Height),
                Is.Not.Empty,
                "the other axis draws a line up it");
            Assert.That(
                grid.Select(quad => Plot.IntersectedWith(quad.Rectangle)),
                Is.EqualTo(grid.Select(quad => quad.Rectangle)),
                "no grid line reaches outside the plot");
        });
    }

    [Test]
    public void Report_AFrameOfAChartOfTwoSeries_CountsWhatBothHeldReadDrewAndWrote()
    {
        TwoSeries();

        WriteAFrame();

        var report = _chart.Report;
        Assert.Multiple(() =>
        {
            Assert.That(report.PointsHeld, Is.EqualTo(20), "ten points in each of two rings");
            Assert.That(report.PointsDrawn, Is.EqualTo(PointsOf(0).Length + PointsOf(1).Length));
            Assert.That(report.Segments, Is.EqualTo(report.PointsDrawn - 2), "a line of n points has n-1");
            Assert.That(report.PointsRead, Is.GreaterThan(0));
        });
    }

    [Test]
    public void WriteDrawList_LabelsWiderThanTheirGutter_StillStartInsideTheChartsOwnBox()
    {
        // A value of many digits in a narrow gutter: the label is as wide as the chart leaves room for and
        // then some, and must still not be drawn left of the chart.
        _chart.Style = Style with { ValueGutter = 2 * PixelSize };
        var series = new ChartSeries(Capacity, Plot.Width);
        for (var tick = 0L; tick < 10; tick++)
        {
            series.Append(tick, tick * 1_000_000);
        }

        _chart.Add(series, Rising);

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.GlyphRuns.Length, Is.GreaterThan(0), "the chart wrote labels");
            Assert.That(_list.Glyphs.ToArray().Select(glyph => glyph.X), Is.All.GreaterThanOrEqualTo(0));
        });
    }

    [Test]
    public void WriteDrawList_AChartNobodyGaveAStyle_DrawsItInTheNeutralOne()
    {
        var plain = new LineChartWidget(new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        Trees.WithChart(tree, plain);
        var series = new ChartSeries(Capacity, 8);
        for (var tick = 0L; tick < 10; tick++)
        {
            series.Append(tick, tick);
        }

        plain.Add(series, Rising);

        tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
        tree.WriteDrawList(_list, default);

        Assert.Multiple(() =>
        {
            Assert.That(plain.Style, Is.EqualTo(ChartStyle.Neutral));
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(ChartStyle.Neutral.PlotBackground));
            Assert.That(_list.Polylines[0].Width, Is.EqualTo((float)ChartStyle.Neutral.LineWidth));
            Assert.That(_list.Polylines[0].Tint, Is.EqualTo(Rising), "the colour the caller gave the series");
        });
    }

    [Test]
    public void WriteDrawList_ASeriesAddedAfterAFrame_IsReducedToThePlotTheChartAlreadyHas()
    {
        TwoSeries();
        WriteAFrame();
        var late = new ChartSeries(Capacity, 2);
        for (var tick = 0L; tick < 10; tick++)
        {
            late.Append(tick, tick);
        }

        _chart.Add(late, Rising);

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(late.PlotColumns, Is.EqualTo(Plot.Width));
            Assert.That(_list.Polylines.Length, Is.EqualTo(3));
        });
    }

    [Test]
    public void WriteDrawList_AChartWhollyOutsideItsClip_WritesNoLineAtAll()
    {
        TwoSeries();
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));

        _chart.WriteDrawList(
            _list, UiScale.One, new LaidOutRect(0, 0, ScreenWidth, ScreenHeight), default);

        Assert.That(_list.Polylines.Length, Is.Zero);
    }

    [Test]
    public void Style_ALineWidthOfNothing_IsRefused() =>
        Assert.That(
            () => _chart.Style = Style with { LineWidth = 0 },
            Throws.InstanceOf<ArgumentOutOfRangeException>());

    private void TwoSeries()
    {
        var rising = new ChartSeries(Capacity, Plot.Width);
        var falling = new ChartSeries(Capacity, Plot.Width);
        for (var tick = 0L; tick < 10; tick++)
        {
            rising.Append(tick, tick);
            falling.Append(tick, 9 - tick);
        }

        _chart.Add(rising, Rising);
        _chart.Add(falling, Falling);
    }

    private void WriteAFrame()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
        _tree.WriteDrawList(_list, default);
    }

    private Vector2[] PointsOf(int series)
    {
        var line = _list.Polylines[series];
        return _list.LinePoints.Slice(line.FirstPoint, line.PointCount).ToArray();
    }
}
