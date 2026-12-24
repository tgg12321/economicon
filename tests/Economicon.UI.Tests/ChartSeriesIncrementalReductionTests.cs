// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The reduction is kept up to date as points arrive rather than recomputed from the ring every frame, so
/// every case here appends one point at a time and compares what the series draws with what a series that
/// read the whole history in one pass draws. They must never differ: a series that drifts from the full
/// pass would show a peak that is not there, or lose one that is, and nothing on screen would say so.
/// </summary>
internal sealed class ChartSeriesIncrementalReductionTests
{
    private const int Capacity = 64;
    private const int Columns = 10;

    [Test]
    public void Reduce_AfterEveryAppendOfASeededSeries_DrawsWhatAFullPassDraws()
    {
        var random = new Random(20261222);
        AssertEqualToAFullPassAfterEveryAppend(
            History(300, tick => (random.NextDouble() * 200) - 100),
            Capacity,
            Columns);
    }

    [Test]
    public void Reduce_AsTheRingWrapsAround_DrawsWhatAFullPassDraws()
    {
        // Five times the ring, so every point is dropped several times over and the oldest whole bucket of
        // the window has to keep moving with them.
        AssertEqualToAFullPassAfterEveryAppend(
            History(5 * Capacity, tick => tick % 7),
            Capacity,
            Columns);
    }

    [Test]
    public void Reduce_ASpikeOnePointWide_DrawsWhatAFullPassDraws()
    {
        AssertEqualToAFullPassAfterEveryAppend(
            History(200, tick => tick == 137 ? 1000 : 1),
            Capacity,
            Columns);
    }

    [Test]
    public void Reduce_AConstantSeries_DrawsWhatAFullPassDraws()
    {
        AssertEqualToAFullPassAfterEveryAppend(History(200, _ => 3), Capacity, Columns);
    }

    [Test]
    public void Reduce_ASeriesOfNegativeValues_DrawsWhatAFullPassDraws()
    {
        AssertEqualToAFullPassAfterEveryAppend(History(200, tick => -1 - (tick % 11)), Capacity, Columns);
    }

    [Test]
    public void Reduce_ASeriesWhoseTicksHaveGaps_DrawsWhatAFullPassDraws()
    {
        // A publication the frame thread skipped leaves no point, so ticks arrive with gaps in them; the
        // gaps leave buckets empty and widen the span the buckets are cut from.
        var history = new ChartPoint[200];
        var tick = 0L;
        for (var i = 0; i < history.Length; i++)
        {
            tick += 1 + (i % 13);
            history[i] = new ChartPoint(tick, i % 17);
        }

        AssertEqualToAFullPassAfterEveryAppend(history, Capacity, Columns);
    }

    [Test]
    public void Reduce_AfterThePlotIsResized_DrawsWhatAFullPassDraws()
    {
        var random = new Random(20261223);
        var history = History(200, _ => random.NextDouble() * 50);
        var series = new ChartSeries(Capacity, Columns);
        var widths = new[] { Columns, 3, 37, 8, 64, Columns };

        for (var appended = 0; appended < history.Length; appended++)
        {
            series.Append(history[appended].Tick, history[appended].Value);
            var columns = widths[appended % widths.Length];
            series.Resize(columns);

            AssertDrawsTheSame(series, history.AsSpan(0, appended + 1), columns);
        }
    }

    [Test]
    public void Reduce_ASeriesWithNoPointsOrOnePoint_DrawsWhatAFullPassDraws()
    {
        var series = new ChartSeries(Capacity, Columns);
        AssertDrawsTheSame(series, [], Columns);

        series.Append(5, 1.25);
        AssertDrawsTheSame(series, [new ChartPoint(5, 1.25)], Columns);
    }

    private static ChartPoint[] History(int points, Func<long, double> value)
    {
        var history = new ChartPoint[points];
        for (var i = 0; i < points; i++)
        {
            history[i] = new ChartPoint(i, value(i));
        }

        return history;
    }

    private static void AssertEqualToAFullPassAfterEveryAppend(
        ReadOnlySpan<ChartPoint> history, int capacity, int columns)
    {
        var series = new ChartSeries(capacity, columns);
        for (var appended = 0; appended < history.Length; appended++)
        {
            series.Append(history[appended].Tick, history[appended].Value);
            AssertDrawsTheSame(series, history[..(appended + 1)], columns);
        }
    }

    // A series filled from a history reads every point of it in one pass, so it is the full pass the
    // incremental series is compared with.
    private static void AssertDrawsTheSame(ChartSeries series, ReadOnlySpan<ChartPoint> history, int columns)
    {
        var fullPass = new ChartSeries(series.Capacity, columns);
        fullPass.Fill(history);

        var incremental = new ChartPoint[2 * columns];
        var reference = new ChartPoint[2 * columns];
        var drawn = series.Reduce(incremental);
        var drawnByFullPass = fullPass.Reduce(reference);

        Assert.That(drawn, Is.EqualTo(drawnByFullPass), $"points drawn after {history.Length} points");
        Assert.That(
            incremental.AsSpan(0, drawn).ToArray(),
            Is.EqualTo(reference.AsSpan(0, drawnByFullPass).ToArray()),
            $"points drawn after {history.Length} points");
    }
}
