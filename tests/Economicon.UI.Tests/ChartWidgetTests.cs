// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A chart as a widget of the tree: laid out, hit-tested and clipped by the same code every other kind goes
/// through, so a chart in a scroll container behaves like a table in one and nothing in the layout knows what
/// a chart is.
/// </summary>
internal sealed class ChartWidgetTests
{
    private const int PixelSize = 4;
    private const int ScreenWidth = 64;
    private const int ScreenHeight = 48;
    private const int ContainerHeight = 24;

    private static readonly string[] OneRow = ["Grain"];
    private static readonly int[] OneColumnWide = [8];

    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        ValueGutter = 16,
        TickGutter = 8,
        LabelGap = 2,
        TargetTicks = 2,
    };

    private LineChartWidget _chart = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _chart = new LineChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        _tree = new WidgetTree();
    }

    [Test]
    public void Add_AChartGrowingInARow_IsGivenTheWholeScreen()
    {
        var chart = Trees.WithChart(_tree, _chart);

        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.RectangleOf(chart), Is.EqualTo(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight)));
            Assert.That(_tree.IdOfKind(_tree.KindOf(chart)), Is.EqualTo(WidgetTree.LineChart));
        });
    }

    [Test]
    public void Add_AChartBesideATableInARow_SharesTheRowWithIt()
    {
        var row = Trees.BodyUnderTheRoot(_tree);
        var table = Trees.TableIn(_tree, row, OneColumnTable());
        var chart = Trees.ChartIn(_tree, row, _chart);

        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.RectangleOf(table).Width, Is.EqualTo(ScreenWidth / 2));
            Assert.That(_tree.RectangleOf(chart), Is.EqualTo(
                new LaidOutRect(ScreenWidth / 2, 0, ScreenWidth / 2, ScreenHeight)));
        });
    }

    [Test]
    public void WidgetUnder_APointOverAChart_FindsTheChart()
    {
        var chart = Trees.WithChart(_tree, _chart);
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.That(_tree.WidgetUnder(ScreenWidth / 2, ScreenHeight / 2), Is.EqualTo(chart));
    }

    [Test]
    public void WidgetUnder_APointOverThePartOfAChartAScrollContainerCutAway_FindsNothingOfIt()
    {
        var chart = ChartHalfOutOfAScrollContainer();
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.WidgetUnder(8, ContainerHeight - 1), Is.EqualTo(chart));
            Assert.That(_tree.WidgetUnder(8, ContainerHeight + 1), Is.Not.EqualTo(chart));
        });
    }

    [Test]
    public void WriteDrawList_AChartHalfOutOfAScrollContainer_WritesItsLinesUnderTheContainersClipAndThePlot()
    {
        var chart = ChartHalfOutOfAScrollContainer();
        FilledSeries();
        var list = NewList();

        _tree.LayOut(ScreenWidth, ScreenHeight);
        list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
        _tree.WriteDrawList(list, default);

        var plotInside = _chart.PlotIn(_tree.RectangleOf(chart))
            .IntersectedWith(new LaidOutRect(0, 0, ScreenWidth, ContainerHeight));
        Assert.That(list.Clips[list.Polylines[0].Clip], Is.EqualTo(plotInside));
    }

    [Test]
    public void StateOf_AChartWidgetAddedWithNoChart_ThrowsNamingTheKind()
    {
        var empty = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.LineChart), new WidgetLayout());

        Assert.That(
            () => _tree.StateOf<LineChartWidget>(empty),
            Throws.InstanceOf<InvalidOperationException>().With.Message.Contains("engine:line-chart"));
    }

    [Test]
    public void WriteDrawList_AChartOnATreeThatHasNotBeenLaidOut_SaysSo()
    {
        Trees.WithChart(_tree, _chart);
        var list = NewList();
        list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));

        Assert.That(() => _tree.WriteDrawList(list, default), Throws.InvalidOperationException);
    }

    // A chart twice the height of the container it sits in, with the rest of the screen below the container,
    // so everything the clip cuts away would be in the frame if it leaked.
    private int ChartHalfOutOfAScrollContainer()
    {
        var container = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = ContainerHeight });
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });
        return _tree.Add(
            container,
            _tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Height = ScreenHeight },
            _chart);
    }

    private static TableWidget OneColumnTable() =>
        new(new WrittenRows([OneRow]), OneColumnWide, 8, new FixedAdvanceFontFace(), PixelSize);

    private static UiDrawList NewList() => new(
        new DrawQuad[64], new DrawGlyphRun[64], new LaidOutGlyph[4096], new DrawPolyline[8], new Vector2[1024]);

    private void FilledSeries()
    {
        var series = new ChartSeries(64, ScreenWidth);
        for (var tick = 0L; tick < 10; tick++)
        {
            series.Append(tick, tick);
        }

        _chart.Add(series, new Rgba(200, 0, 0, 255));
    }
}
