// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Charts bound to a view model's properties by name: what a line chart's series records as publications
/// arrive, and what a bar chart shows of a list property. A chart follows the same version its other bound
/// widgets do, so a frame in which the property did not move leaves the history as it was.
/// </summary>
public class BoundChartsTests
{
    private const int PlotColumns = 64;
    private const int Capacity = 16;
    private const int PixelSize = 6;
    private const int DegreesColumn = 1;

    private static readonly Rgba Ink = new(0, 200, 0, 255);

    private WarmthView _view = null!;
    private BoundValues<WarmthView> _bound = null!;
    private ChartSeries _series = null!;

    [SetUp]
    public void SetUp()
    {
        _view = new WarmthView();
        _bound = new BoundValues<WarmthView>(_view);
        _series = new ChartSeries(Capacity, PlotColumns);
    }

    [Test]
    public void Refresh_ASeriesBoundToAWholeProperty_AppendsWhatThePropertyHoldsAtThatTick()
    {
        _bound.Charts(_series, "Warmth", _view.Whole);
        _view.Warmth = 21;

        _bound.Refresh(tick: 4);

        Assert.That(PointsOf(_series), Is.EqualTo(new[] { new ChartPoint(4, 21) }));
    }

    [Test]
    public void Charts_ASeriesBoundToAPropertyAlreadyFilled_HoldsNoPointUntilAPublicationArrives()
    {
        _view.Warmth = 21;

        _bound.Charts(_series, "Warmth", _view.Whole);

        Assert.That(_series.PointsHeld, Is.Zero, "a chart's history starts empty and is never back-filled");
    }

    /// <summary>
    /// The first publication is recorded whatever it carries, because a series holding no point has nothing
    /// to compare against: a game whose first published value happens to be the zero its property started at
    /// would otherwise lose that publication, and its chart would begin a publication late.
    /// </summary>
    [Test]
    public void Refresh_TheFirstPublicationCarryingWhatThePropertyAlreadyHeld_AppendsItAllTheSame()
    {
        _bound.Charts(_series, "Warmth", _view.Whole);
        _view.Warmth = 0;

        var written = _bound.Refresh(tick: 4);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(1));
            Assert.That(PointsOf(_series), Is.EqualTo(new[] { new ChartPoint(4, 0) }));
        });
    }

    /// <summary>
    /// And not before the world has published once: minus one is no tick, so a frame drawn before the first
    /// publication leaves an empty history empty.
    /// </summary>
    [Test]
    public void Refresh_BeforeTheWorldHasPublishedOnce_LeavesTheHistoryEmpty()
    {
        _bound.Charts(_series, "Warmth", _view.Whole);

        var written = _bound.Refresh(tick: -1);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.Zero);
            Assert.That(_series.PointsHeld, Is.Zero);
        });
    }

    [Test]
    public void Refresh_APublicationInWhichTheBoundPropertyDidNotMove_AppendsNothing()
    {
        _bound.Charts(_series, "Warmth", _view.Whole);
        _view.Warmth = 21;
        _bound.Refresh(tick: 4);

        var written = _bound.Refresh(tick: 5);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.Zero);
            Assert.That(_series.PointsHeld, Is.EqualTo(1));
        });
    }

    [Test]
    public void Refresh_TheTickTheSeriesAlreadyHolds_LeavesNoSecondPoint()
    {
        _bound.Charts(_series, "Warmth", _view.Whole);
        _view.Warmth = 21;
        _bound.Refresh(tick: 4);
        _view.Warmth = 22;

        var written = _bound.Refresh(tick: 4);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.Zero);
            Assert.That(PointsOf(_series), Is.EqualTo(new[] { new ChartPoint(4, 21) }));
        });
    }

    [Test]
    public void Refresh_ASeriesBoundToAFixedPointProperty_AppendsTheNumberItStandsFor()
    {
        _bound.Charts(_series, "average", _view.FixedPoint);
        _view.Mean = Fixed64.One + Fixed64.FromRaw(1L << 31);

        _bound.Refresh(tick: 1);

        Assert.That(PointsOf(_series), Is.EqualTo(new[] { new ChartPoint(1, 1.5) }));
    }

    [Test]
    public void Charts_ASeriesBoundToAPropertyOfAnotherKind_ThrowsNamingTheViewModel()
    {
        var thrown = Assert.Throws<ArgumentException>(() => _bound.Charts(_series, "Place", _view.Whole));

        Assert.That(thrown!.Message, Does.Contain("WarmthView").And.Contain("Place"));
    }

    [Test]
    public void Charts_ABarChartBoundToAListProperty_ShowsOneBarARowInTheListsOwnOrder()
    {
        _view.Readings.Take(Degrees(3, 1, 2));
        var chart = ABarChart();

        _bound.Charts(chart, "Readings", DegreesColumn, Ink, _view.Rows);

        Assert.Multiple(() =>
        {
            Assert.That(chart.BarCount, Is.EqualTo(3));
            Assert.That(BarsOf(chart), Is.EqualTo(new double[] { 3, 1, 2 }));
            Assert.That(chart.Colour, Is.EqualTo(Ink));
        });
    }

    [Test]
    public void Refresh_AListThatGrew_ShowsABarForEveryRowItNowHolds()
    {
        var chart = ABarChart();
        _bound.Charts(chart, "Readings", DegreesColumn, Ink, _view.Rows);
        _view.Readings.Take(Degrees(3, 1, 2, 4));

        var written = _bound.Refresh(tick: 1);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(1));
            Assert.That(BarsOf(chart), Is.EqualTo(new double[] { 3, 1, 2, 4 }));
        });
    }

    // A source reports the rows whose values moved and the rows it grew by, and says nothing about rows it
    // dropped, so a chart that watched the reports alone would keep drawing bars for rows that are gone.
    [Test]
    public void Refresh_AListThatShrankWithoutChangingTheRowsItKept_DrawsNoBarForTheRowsItDropped()
    {
        _view.Readings.Take(Degrees(3, 1, 2));
        var chart = ABarChart();
        _bound.Charts(chart, "Readings", DegreesColumn, Ink, _view.Rows);
        _view.Readings.Take(Degrees(3, 1));

        var written = _bound.Refresh(tick: 1);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(1));
            Assert.That(BarsOf(chart), Is.EqualTo(new double[] { 3, 1 }));
        });
    }

    [Test]
    public void Refresh_AFrameInWhichTheBoundListDidNotMove_WritesIntoNoBarChart()
    {
        _view.Readings.Take(Degrees(3, 1, 2));
        var chart = ABarChart();
        _bound.Charts(chart, "Readings", DegreesColumn, Ink, _view.Rows);

        Assert.That(_bound.Refresh(tick: 1), Is.Zero);
    }

    [Test]
    public void Charts_ABarChartBoundToAWholeNumberColumn_ShowsEachRowsNumber()
    {
        _view.Stations.Take([new Station { Entity = 7 }, new Station { Entity = 9 }]);
        var chart = ABarChart();

        _bound.Charts(chart, "Stations", column: 0, Ink, _view.Rows);

        Assert.That(BarsOf(chart), Is.EqualTo(new double[] { 7, 9 }));
    }

    [Test]
    public void Charts_ABarChartBoundToAColumnTheRowsDoNotHave_ThrowsNamingTheColumnCount()
    {
        var chart = ABarChart();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _bound.Charts(chart, "Stations", column: 1, Ink, _view.Rows));
    }

    [Test]
    public void Charts_ABarChartBoundToAPropertyOfAnotherKind_ThrowsNamingTheViewModel()
    {
        var chart = ABarChart();

        var thrown = Assert.Throws<ArgumentException>(
            () => _bound.Charts(chart, "Warmth", column: 0, Ink, _view.Rows));

        Assert.That(thrown!.Message, Does.Contain("WarmthView").And.Contain("Warmth"));
    }

    private static BarChartWidget ABarChart() => new(new FixedAdvanceFontFace(), PixelSize);

    private static Reading[] Degrees(params int[] degrees)
    {
        var rows = new Reading[degrees.Length];
        for (var row = 0; row < degrees.Length; row++)
        {
            rows[row] = new Reading { Entity = row, Degrees = degrees[row] };
        }

        return rows;
    }

    private static double[] BarsOf(BarChartWidget chart)
    {
        var bars = new double[chart.BarCount];
        for (var bar = 0; bar < bars.Length; bar++)
        {
            bars[bar] = chart.ValueOf(bar);
        }

        return bars;
    }

    private static ChartPoint[] PointsOf(ChartSeries series)
    {
        var points = new ChartPoint[series.PointsHeld];
        series.CopyPointsTo(points);
        return points;
    }
}
