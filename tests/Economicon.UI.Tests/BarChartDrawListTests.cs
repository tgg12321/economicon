// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a bar chart writes into a draw list: the plot and its grid, then one upright rectangle per value
/// standing on the zero line, up for a positive value and down for a negative one, then the axis labels, with
/// the bars cut to the plot (work/m5-charts/plan.json, T5).
/// </summary>
internal sealed class BarChartDrawListTests
{
    private const int PixelSize = 4;
    private const int ScreenWidth = 64;
    private const int ScreenHeight = 44;

    /// <summary>The clip the plot, the grid and the labels are written under: the whole screen.</summary>
    private const int TheFrame = 0;

    /// <summary>The clip the bars are written under, which is the plot.</summary>
    private const int ThePlot = 1;

    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        PlotBackground = new Rgba(10, 10, 10, 255),
        Grid = new Rgba(20, 20, 20, 255),
        Labels = new Rgba(30, 30, 30, 255),
        GridWidth = 1,
        LabelGap = 2,
        BarGap = 1,
        ValueGutter = 20,
        TickGutter = 12,
        TargetTicks = 2,
    };

    private static readonly Rgba Ink = new(200, 0, 0, 255);

    private BarChartWidget _chart = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private int _widget;

    /// <summary>Where the plot sits once the gutters are taken off the whole screen.</summary>
    private static LaidOutRect Plot =>
        new(Style.ValueGutter, 0, ScreenWidth - Style.ValueGutter, ScreenHeight - Style.TickGutter);

    [SetUp]
    public void SetUp()
    {
        _chart = new BarChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        _tree = new WidgetTree();
        _widget = Trees.WithBarChart(_tree, _chart);
        _list = new UiDrawList(
            new DrawQuad[256],
            new DrawGlyphRun[64],
            new LaidOutGlyph[4096],
            new DrawPolyline[4],
            new Vector2[64]);
    }

    [Test]
    public void Add_ABarChartGrowingInARow_IsGivenTheWholeScreenAndKnownByItsOwnId()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(
                _tree.RectangleOf(_widget),
                Is.EqualTo(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight)),
                "a chart is laid out like any other widget");
            Assert.That(_tree.IdOfKind(_tree.KindOf(_widget)), Is.EqualTo(WidgetTree.BarChart));
        });
    }

    [Test]
    public void WidgetUnder_APointOverABarChart_FindsTheChart()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.That(_tree.WidgetUnder(ScreenWidth / 2, ScreenHeight / 2), Is.EqualTo(_widget));
    }

    [Test]
    public void StateOf_ABarChartWidgetAddedWithNoChart_ThrowsNamingTheKind()
    {
        var tree = new WidgetTree();
        var empty = tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.BarChart), new WidgetLayout());

        Assert.That(
            () => tree.StateOf<BarChartWidget>(empty),
            Throws.InstanceOf<InvalidOperationException>().With.Message.Contains("engine:bar-chart"));
    }

    [Test]
    public void WriteDrawList_ABarChart_WritesThePlotThenItsGridThenTheBarsThenTheLabels()
    {
        _chart.Show([1, 2, 3, 4], Ink);

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0], Is.EqualTo(
                new DrawQuad(Plot, Style.PlotBackground, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen)));
            Assert.That(Bars(), Has.Length.EqualTo(4), "one quad per value, after the grid");
            Assert.That(
                _list.Quads[1..^4].ToArray().Select(quad => quad.Tint),
                Is.All.EqualTo(Style.Grid),
                "every quad between the plot and the bars is a grid line");
            Assert.That(
                _list.GlyphRuns.ToArray().Select(run => run.Tint),
                Is.All.EqualTo(Style.Labels),
                "every glyph run is an axis label");
            Assert.That(_list.GlyphRuns.Length, Is.GreaterThanOrEqualTo(4), "both axes keep their labels");
        });
    }

    [Test]
    public void WriteDrawList_APositiveAndANegativeValue_DrawsThemFromOneSharedZeroLine()
    {
        _chart.Show([5, -5], Ink);

        WriteAFrame();

        var bars = Bars();
        Assert.Multiple(() =>
        {
            Assert.That(
                bars[0].Rectangle.Y + bars[0].Rectangle.Height,
                Is.EqualTo(bars[1].Rectangle.Y),
                "the positive bar ends where the negative one starts, which is the zero line");
            Assert.That(bars[0].Rectangle.Height, Is.GreaterThan(1), "the positive bar reaches up from it");
            Assert.That(bars[1].Rectangle.Height, Is.GreaterThan(1), "and the negative one down from it");
        });
    }

    [Test]
    public void WriteDrawList_EveryValuePositive_StandsEveryBarOnTheSameFoot()
    {
        _chart.Show([3, 7, 9, 4], Ink);

        WriteAFrame();

        var feet = Bars().Select(bar => bar.Rectangle.Y + bar.Rectangle.Height).Distinct().ToArray();
        Assert.That(feet, Has.Length.EqualTo(1), "every bar ends on the zero line");
    }

    [Test]
    public void WriteDrawList_ValuesWellAboveZero_DrawsEachBarAsTallAsItsShareOfTheTallest()
    {
        // The value axis of a bar chart always reaches zero, so a bar of half the tallest value is half as
        // tall. An axis that spanned the values alone would draw this one as a sliver.
        _chart.Show([50, 100], Ink);

        WriteAFrame();

        var bars = Bars();
        Assert.That(
            bars[0].Rectangle.Height,
            Is.EqualTo(bars[1].Rectangle.Height / 2).Within(1),
            "half the value, half the bar");
    }

    [Test]
    public void WriteDrawList_AValueOfExactlyZero_StillDrawsABarOfItsOwn()
    {
        _chart.Show([0, 10], Ink);

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(Bars(), Has.Length.EqualTo(2));
            Assert.That(Bars()[0].Rectangle.Height, Is.GreaterThanOrEqualTo(1), "a reading of nothing shows");
        });
    }

    [Test]
    public void WriteDrawList_ABarChart_KeepsEveryBarInsideThePlot()
    {
        _chart.Show([8, -3, 0, 5, -9, 2], Ink);

        WriteAFrame();

        var bars = Bars().Select(bar => bar.Rectangle).ToArray();
        Assert.That(
            bars.Select(bar => Plot.IntersectedWith(bar)),
            Is.EqualTo(bars),
            "no bar reaches outside the plot");
    }

    [Test]
    public void WriteDrawList_ABarChart_StandsEachBarAtItsOwnPlaceOnTheAxisAcross()
    {
        // The axis counts bars, so a grid line up the plot falls on the left edge of the bar it names. Ten
        // bars and a target of three ticks give lines at bars 0, 5 and 10, the last of them past the bars.
        _chart.Style = Style with { TargetTicks = 3 };
        _chart.Show([1, 2, 3, 4, 5, 6, 7, 8, 9, 10], Ink);

        WriteAFrame();

        var lines = _list.Quads.ToArray()
            .Where(quad => quad.Tint == Style.Grid && quad.Rectangle.Height == Plot.Height)
            .Select(quad => quad.Rectangle.X)
            .ToArray();
        var bars = Bars();
        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Length.EqualTo(3), "the ticks of ten bars at a target of three");
            Assert.That(bars[0].Rectangle.X, Is.EqualTo(lines[0]), "the first bar stands on the first tick");
            Assert.That(bars[5].Rectangle.X, Is.EqualTo(lines[1]), "and the sixth on the middle one");
        });
    }

    [Test]
    public void WriteDrawList_ABarChart_CutsTheBarsToThePlotAndNothingElse()
    {
        _chart.Show([1, -2, 3], Ink);

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Clips[ThePlot], Is.EqualTo(Plot));
            Assert.That(Bars().Select(bar => bar.Clip), Is.All.EqualTo(ThePlot));
            Assert.That(_list.Quads[0].Clip, Is.EqualTo(TheFrame), "the plot itself is under the frame's clip");
            Assert.That(_list.GlyphRuns.ToArray().Select(run => run.Clip), Is.All.EqualTo(TheFrame));
        });
    }

    [Test]
    public void WriteDrawList_ABarChartWithNoValuesYet_WritesItsPlotAndNothingElse()
    {
        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads.ToArray(), Is.EqualTo(new[]
            {
                new DrawQuad(Plot, Style.PlotBackground, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            }));
            Assert.That(_list.GlyphRuns.Length, Is.Zero);
            Assert.That(_chart.Report, Is.EqualTo(new ChartReport(0, 0, 0, 0)));
        });
    }

    [Test]
    public void WriteDrawList_ABarChartWhollyOutsideItsClip_WritesNoBarAtAll()
    {
        _chart.Show([1, 2, 3], Ink);
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));

        _chart.WriteDrawList(_list, UiScale.One, new LaidOutRect(0, 0, ScreenWidth, ScreenHeight), default);

        Assert.That(Bars(), Is.Empty);
    }

    [Test]
    public void Report_AFrameOfABarChart_CountsTheBarsItHeldAndDrew()
    {
        _chart.Show([1, 2, 3, 4, 5], Ink);

        WriteAFrame();

        Assert.That(_chart.Report, Is.EqualTo(new ChartReport(5, 5, 5, 0)));
    }

    [Test]
    public void Show_AShorterListThanLast_DrawsOnlyTheValuesItWasGiven()
    {
        _chart.Show([1, 2, 3, 4, 5], Ink);
        WriteAFrame();

        _chart.Show([6, 7], Ink);
        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_chart.BarCount, Is.EqualTo(2));
            Assert.That(Bars(), Has.Length.EqualTo(2));
            Assert.That(_chart.ValueOf(0), Is.EqualTo(6));
        });
    }

    [Test]
    public void WriteDrawList_ABarChartNobodyGaveAStyle_DrawsItInTheNeutralOne()
    {
        var plain = new BarChartWidget(new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        Trees.WithBarChart(tree, plain);
        plain.Show([1, 2, 3], Ink);

        tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
        tree.WriteDrawList(_list, default);

        Assert.Multiple(() =>
        {
            Assert.That(plain.Style, Is.EqualTo(ChartStyle.Neutral));
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(ChartStyle.Neutral.PlotBackground));
            Assert.That(Bars().Select(bar => bar.Tint), Is.All.EqualTo(Ink), "the colour the caller gave");
        });
    }

    [Test]
    public void Style_ABarGapOfLessThanNothing_IsRefused() =>
        Assert.That(
            () => _chart.Style = Style with { BarGap = -1 },
            Throws.InstanceOf<ArgumentOutOfRangeException>());

    [Test]
    public void ValueOf_ABarTheChartDoesNotShow_IsRefused()
    {
        _chart.Show([1, 2], Ink);

        Assert.That(() => _chart.ValueOf(2), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    private void WriteAFrame()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
        _tree.WriteDrawList(_list, default);
    }

    /// <summary>The quads of the bars themselves, which are the only ones drawn in the caller's colour.</summary>
    private DrawQuad[] Bars() => _list.Quads.ToArray().Where(quad => quad.Tint == Ink).ToArray();
}
