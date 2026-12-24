// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a series of the size the chart budget names costs in memory, measured rather than worked out: a game
/// that draws sixteen of them pays this sixteen times, so the reduction data beside the history has to stay a
/// small part of it (work/m5-charts/goal.md, <c>Performance</c>).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ChartSeriesMemoryTests
{
    private const int Points = 100_000;

    // As many columns as the widest screen the budget names, which is more than its plot leaves: the buckets
    // measured here are an upper bound on the ones a chart on that screen really builds.
    private const int PlotColumns = 2_560;

    // A point is a tick and a value, eight bytes each, so the history itself is this much of what a series
    // costs and everything over it is the reduction's.
    private const int BytesAPoint = 16;

    [Test]
    public void ChartSeries_OfAHundredThousandPoints_CostsLittleMoreThanItsPointsAlone()
    {
        var points = (long)Points * BytesAPoint;
        var series = default(ChartSeries);

        var bytes = Allocation.Measure(
            warmUpRuns: 1, measuredRuns: 1, _ => series = new ChartSeries(Points, PlotColumns));

        // The number the goal asks to be recorded, so a run of this test states it rather than leaving it to
        // be worked out from the layout of a point.
        TestContext.Out.WriteLine(
            FormattableString.Invariant(
                $"A series of {Points} points reducing to {PlotColumns} columns costs {bytes} bytes."));

        Assert.Multiple(() =>
        {
            Assert.That(series!.Capacity, Is.EqualTo(Points), "the series was really built");
            Assert.That(bytes, Is.InRange(points, points + (points / 4)));
        });
    }
}
