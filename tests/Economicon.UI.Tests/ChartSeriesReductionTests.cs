// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Reducing a series to a plot: at most two points for each physical pixel column, and never a column's
/// lowest or highest value lost, so a spike one point wide still reaches the screen.
/// </summary>
internal sealed class ChartSeriesReductionTests
{
    private const int LogicalPlotWidth = 200;

    [Test]
    public void Reduce_AnEmptySeries_DrawsNothing()
    {
        var series = new ChartSeries(64, 16);
        var into = new ChartPoint[32];

        var drawn = series.Reduce(into);

        Assert.Multiple(() =>
        {
            Assert.That(drawn, Is.Zero);
            Assert.That(series.Report.PointsDrawn, Is.Zero);
        });
    }

    [Test]
    public void Reduce_OnePoint_DrawsThatPointOnce()
    {
        var series = new ChartSeries(64, 16);
        series.Append(7, 1.5);
        var into = new ChartPoint[32];

        var drawn = series.Reduce(into);

        Assert.Multiple(() =>
        {
            Assert.That(drawn, Is.EqualTo(1));
            Assert.That(into[0], Is.EqualTo(new ChartPoint(7, 1.5)));
        });
    }

    [Test]
    public void Reduce_ASpaceTooSmallForThePlot_Throws()
    {
        var series = new ChartSeries(64, 16);

        Assert.That(() => series.Reduce(new ChartPoint[31]), Throws.InstanceOf<ArgumentException>());
    }

    [TestCase(1, 1)]
    [TestCase(3, 2)]
    [TestCase(2, 1)]
    public void Reduce_MorePointsThanThePlotHasColumns_DrawsAtMostTwoForEachColumn(
        int scaleNumerator, int scaleDenominator)
    {
        var columns = UiScale.OfRatio(scaleNumerator, scaleDenominator).PixelsOf(LogicalPlotWidth);
        var series = new ChartSeries(10_000, columns);
        for (var tick = 0L; tick < 10_000; tick++)
        {
            series.Append(tick, Wobble(tick));
        }

        var into = new ChartPoint[2 * columns];
        var drawn = series.Reduce(into);

        var perColumn = new int[columns];
        foreach (var point in into.AsSpan(0, drawn))
        {
            perColumn[series.ColumnOfTick(point.Tick)]++;
        }

        Assert.Multiple(() =>
        {
            Assert.That(drawn, Is.LessThanOrEqualTo(2 * columns));
            Assert.That(perColumn, Is.All.LessThanOrEqualTo(2));
            Assert.That(perColumn, Has.Some.EqualTo(2), "a wobbling series fills its columns");
        });
    }

    [Test]
    public void Reduce_ASpikeOnePointWide_KeepsIt()
    {
        const int Columns = 16;
        var series = new ChartSeries(1_024, Columns);
        for (var tick = 0L; tick < 1_024; tick++)
        {
            series.Append(tick, tick == 500 ? 99 : 1);
        }

        var into = new ChartPoint[2 * Columns];
        var drawn = series.Reduce(into);

        Assert.That(into.AsSpan(0, drawn).ToArray(), Has.Some.EqualTo(new ChartPoint(500, 99)));
    }

    [Test]
    public void Reduce_PointsThatShareAColumn_DrawsThemInTickOrder()
    {
        var series = new ChartSeries(1_024, 16);
        for (var tick = 0L; tick < 1_024; tick++)
        {
            series.Append(tick, Wobble(tick));
        }

        var into = new ChartPoint[32];
        var drawn = series.Reduce(into);

        var ticks = new long[drawn];
        for (var i = 0; i < drawn; i++)
        {
            ticks[i] = into[i].Tick;
        }

        Assert.That(ticks, Is.Ordered.Ascending);
    }

    [Test]
    public void Reduce_AConstantSeries_DrawsOnePointForEachColumnItFills()
    {
        const int Columns = 8;
        var series = new ChartSeries(256, Columns);
        for (var tick = 0L; tick < 256; tick++)
        {
            series.Append(tick, 4);
        }

        var into = new ChartPoint[2 * Columns];
        var drawn = series.Reduce(into);

        Assert.Multiple(() =>
        {
            Assert.That(drawn, Is.EqualTo(Columns), "the lowest and the highest of a flat column are one point");
            Assert.That(into.AsSpan(0, drawn).ToArray(), Is.All.Matches<ChartPoint>(point => point.Value == 4));
        });
    }

    [Test]
    public void Reduce_ASeriesOfNegativeValues_KeepsItsLowestAndHighest()
    {
        const int Columns = 4;
        var series = new ChartSeries(64, Columns);
        for (var tick = 0L; tick < 64; tick++)
        {
            series.Append(tick, -1 - Wobble(tick));
        }

        var into = new ChartPoint[2 * Columns];
        var drawn = series.Reduce(into);

        var drawnPoints = into.AsSpan(0, drawn).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(drawnPoints, Is.All.Matches<ChartPoint>(point => point.Value < 0));
            Assert.That(drawnPoints.Select(point => point.Value), Has.Member(LowestOf(64)));
        });
    }

    // Several shapes of plot, so that a column covers one bucket of the grid in some and two in others:
    // a column that merges two buckets is where a lost peak would hide.
    [TestCase(1_024, 16)]
    [TestCase(1_536, 16)]
    [TestCase(1_000, 7)]
    [TestCase(300, 200)]
    [TestCase(64, 64)]
    public void Reduce_EveryColumnOfThePlot_KeepsTheLowestAndHighestPointInIt(int points, int columns)
    {
        var series = new ChartSeries(points, columns);
        for (var tick = 0L; tick < points; tick++)
        {
            series.Append(tick, Wobble(tick));
        }

        var drawn = new ChartPoint[2 * columns];
        var drawnCount = series.Reduce(drawn);

        Assert.That(
            ExtremesByColumn(drawn.AsSpan(0, drawnCount), series, columns),
            Is.EqualTo(ExtremesByColumn(PointsOf(series), series, columns)));
    }

    [Test]
    public void ColumnOfTick_ATickTheSeriesDoesNotHold_Throws()
    {
        var series = new ChartSeries(64, 8);
        series.Append(10, 1);

        Assert.Multiple(() =>
        {
            Assert.That(() => series.ColumnOfTick(9), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => series.ColumnOfTick(11), Throws.InstanceOf<ArgumentOutOfRangeException>());
        });
    }

    // The lowest and the highest value in each column, counted from the points themselves rather than from
    // the reduction, so that the two can be compared without sharing any of the reduction's working.
    private static (double Lowest, double Highest)[] ExtremesByColumn(
        ReadOnlySpan<ChartPoint> points, ChartSeries series, int columns)
    {
        var extremes = new (double Lowest, double Highest)[columns];
        Array.Fill(extremes, (double.PositiveInfinity, double.NegativeInfinity));
        foreach (var point in points)
        {
            var column = series.ColumnOfTick(point.Tick);
            extremes[column] = (
                Math.Min(extremes[column].Lowest, point.Value),
                Math.Max(extremes[column].Highest, point.Value));
        }

        return extremes;
    }

    private static ChartPoint[] PointsOf(ChartSeries series)
    {
        var points = new ChartPoint[series.PointsHeld];
        series.CopyPointsTo(points);
        return points;
    }

    // A value that moves up and down by a different amount at every tick, so that neither the lowest nor
    // the highest of a column is the point a simpler reduction would have kept anyway.
    private static double Wobble(long tick) => ((tick * 37) % 101) / 10.0;

    private static double LowestOf(int ticks)
    {
        var lowest = double.PositiveInfinity;
        for (var tick = 0L; tick < ticks; tick++)
        {
            lowest = Math.Min(lowest, -1 - Wobble(tick));
        }

        return lowest;
    }

    /// <summary>
    /// What a tooltip and a game reading its own history ask for: the value a publication carried, not the
    /// one the reduction kept. The point asked for here is neither its column's lowest nor its highest, so
    /// the reduction leaves it out of what is drawn, and the series still answers what was published
    /// (work/m5-charts/plan.json, T7).
    /// </summary>
    [Test]
    public void CopyPointsTo_APointNeitherTheLowestNorTheHighestOfItsColumn_AnswersTheValueAsPublished()
    {
        var series = new ChartSeries(8, plotColumns: 1);
        series.Append(1, 10);
        series.Append(2, 7.25);
        series.Append(3, -4);
        var into = new ChartPoint[2];

        var drawn = series.Reduce(into);
        var points = new ChartPoint[3];
        series.CopyPointsTo(points);

        Assert.Multiple(() =>
        {
            Assert.That(drawn, Is.EqualTo(2), "the column's lowest and highest and nothing else");
            Assert.That(into[..2], Is.EqualTo(new[] { new ChartPoint(1, 10), new ChartPoint(3, -4) }));
            Assert.That(points[1], Is.EqualTo(new ChartPoint(2, 7.25)), "the point the reduction left out");
        });
    }
}
