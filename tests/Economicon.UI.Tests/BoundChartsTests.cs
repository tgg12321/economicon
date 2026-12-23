// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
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

    private static ChartPoint[] PointsOf(ChartSeries series)
    {
        var points = new ChartPoint[series.PointsHeld];
        series.CopyPointsTo(points);
        return points;
    }
}
