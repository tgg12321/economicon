// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The fixed ring a chart series keeps its history in: it holds the newest points and nothing else, each
/// with the tick it came from, and a game that has a history of its own fills it in one call.
/// </summary>
internal sealed class ChartSeriesTests
{
    private const int PlotColumns = 16;

    [Test]
    public void Append_FewerPointsThanTheRingHolds_HoldsThemAll()
    {
        var series = new ChartSeries(8, PlotColumns);

        series.Append(1, 10);
        series.Append(2, 20);

        Assert.That(series.PointsHeld, Is.EqualTo(2));
    }

    [Test]
    public void Append_MorePointsThanTheRingHolds_DropsTheOldestAndKeepsTheNewest()
    {
        var series = new ChartSeries(4, PlotColumns);
        for (var tick = 1L; tick <= 6; tick++)
        {
            series.Append(tick, tick * 10);
        }

        var points = new ChartPoint[4];
        var held = series.CopyPointsTo(points);

        Assert.Multiple(() =>
        {
            Assert.That(series.PointsHeld, Is.EqualTo(4));
            Assert.That(held, Is.EqualTo(4));
            Assert.That(points, Is.EqualTo(new[]
            {
                new ChartPoint(3, 30),
                new ChartPoint(4, 40),
                new ChartPoint(5, 50),
                new ChartPoint(6, 60),
            }));
        });
    }

    [Test]
    public void Append_ATickThatIsNotAfterTheNewestPoint_Throws()
    {
        var series = new ChartSeries(4, PlotColumns);
        series.Append(5, 1);

        Assert.Multiple(() =>
        {
            Assert.That(() => series.Append(5, 2), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => series.Append(4, 2), Throws.InstanceOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void Append_ANegativeTick_Throws()
    {
        var series = new ChartSeries(4, PlotColumns);

        Assert.That(() => series.Append(-1, 1), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Append_AValueThatIsNotANumber_Throws()
    {
        var series = new ChartSeries(4, PlotColumns);

        Assert.Multiple(() =>
        {
            Assert.That(() => series.Append(1, double.NaN), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => series.Append(1, double.PositiveInfinity), Throws.InstanceOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void Fill_AHistoryTheRingHolds_HoldsAllOfIt()
    {
        var series = new ChartSeries(8, PlotColumns);

        series.Fill([new ChartPoint(1, 10), new ChartPoint(4, 40)]);

        var points = new ChartPoint[8];
        var held = series.CopyPointsTo(points);

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.EqualTo(2));
            Assert.That(points[0], Is.EqualTo(new ChartPoint(1, 10)));
            Assert.That(points[1], Is.EqualTo(new ChartPoint(4, 40)));
        });
    }

    [Test]
    public void Fill_AHistoryLongerThanTheRing_KeepsItsNewestPoints()
    {
        var series = new ChartSeries(3, PlotColumns);

        series.Fill([
            new ChartPoint(1, 10),
            new ChartPoint(2, 20),
            new ChartPoint(3, 30),
            new ChartPoint(4, 40),
            new ChartPoint(5, 50),
        ]);

        var points = new ChartPoint[3];
        series.CopyPointsTo(points);

        Assert.That(points, Is.EqualTo(new[]
        {
            new ChartPoint(3, 30),
            new ChartPoint(4, 40),
            new ChartPoint(5, 50),
        }));
    }

    [Test]
    public void Fill_OverAHistoryAlreadyThere_ReplacesIt()
    {
        var series = new ChartSeries(4, PlotColumns);
        series.Append(100, 1);

        series.Fill([new ChartPoint(1, 10), new ChartPoint(2, 20)]);

        var points = new ChartPoint[4];
        var held = series.CopyPointsTo(points);

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.EqualTo(2));
            Assert.That(points[0], Is.EqualTo(new ChartPoint(1, 10)));
        });
    }

    [Test]
    public void Fill_AHistoryNotInTickOrder_Throws()
    {
        var series = new ChartSeries(4, PlotColumns);

        Assert.Multiple(() =>
        {
            Assert.That(
                () => series.Fill([new ChartPoint(2, 20), new ChartPoint(1, 10)]),
                Throws.InstanceOf<ArgumentException>());
            Assert.That(
                () => series.Fill([new ChartPoint(2, 20), new ChartPoint(2, 10)]),
                Throws.InstanceOf<ArgumentException>());
        });
    }

    [Test]
    public void Append_AfterAFill_CarriesOnFromTheNewestPointFilled()
    {
        var series = new ChartSeries(4, PlotColumns);
        series.Fill([new ChartPoint(1, 10), new ChartPoint(2, 20)]);

        Assert.Multiple(() =>
        {
            Assert.That(() => series.Append(2, 30), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => series.Append(3, 30), Throws.Nothing);
            Assert.That(series.PointsHeld, Is.EqualTo(3));
        });
    }

    [Test]
    public void Constructor_ACapacityOrAColumnCountAtOrBelowZero_Throws()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => new ChartSeries(0, PlotColumns), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new ChartSeries(8, 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void Resize_AColumnCountAtOrBelowZero_Throws()
    {
        var series = new ChartSeries(8, PlotColumns);

        Assert.That(() => series.Resize(0), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Resize_AWiderPlot_AnswersTheNewColumnCount()
    {
        var series = new ChartSeries(8, PlotColumns);

        series.Resize(64);

        Assert.That(series.PlotColumns, Is.EqualTo(64));
    }
}
