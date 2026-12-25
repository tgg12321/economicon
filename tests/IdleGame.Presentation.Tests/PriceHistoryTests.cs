// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using Economicon.UI;
using NUnit.Framework;

namespace IdleGame.Presentation.Tests;

/// <summary>
/// The price chart of the market screen: a series bound to the price the game publishes for the good the
/// screen shows. One publication puts at most one point in it, and a tick the series already holds puts
/// none, so the line a player reads is the game's own history.
/// </summary>
[TestFixture]
internal sealed class PriceHistoryTests
{
    private const int Goods = 3;
    private const int Kinds = 3;

    private static readonly long[] UpgradeCosts = [500, 200, 1_000];

    [Test]
    public void Record_OfAPublishedPrice_PutsThePriceOfTheGoodTheScreenShowsInTheSeries()
    {
        var readings = NewReadings();
        var history = new PriceHistory();
        history.Follow(readings);
        readings.ShowTheGoods(tick: 4, GoodsPricedAt(7));

        var recorded = history.Record(tick: 4);

        var points = new ChartPoint[1];
        Assert.Multiple(() =>
        {
            Assert.That(recorded, Is.True);
            Assert.That(history.PointsHeld, Is.EqualTo(1));
            Assert.That(history.CopyPointsTo(points), Is.EqualTo(1));
            Assert.That(points[0].Tick, Is.EqualTo(4));
            Assert.That(points[0].Value, Is.EqualTo(7).Within(0.001));
        });
    }

    /// <summary>
    /// A frame drawing a publication the series already holds records nothing: a game drawn at a hundred and
    /// forty frames a second would otherwise flood one tick's price across the whole plot.
    /// </summary>
    [Test]
    public void Record_OfATickTheSeriesAlreadyHolds_PutsNoSecondPointInIt()
    {
        var readings = NewReadings();
        var history = new PriceHistory();
        history.Follow(readings);
        readings.ShowTheGoods(tick: 4, GoodsPricedAt(7));
        history.Record(tick: 4);

        var again = history.Record(tick: 4);

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.False);
            Assert.That(history.PointsHeld, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// Each publication of a moved price is one point of the line, in the order the game published them.
    /// </summary>
    [Test]
    public void Record_OfEveryPublication_PutsOnePointInTheSeriesForEachOfThem()
    {
        var readings = NewReadings();
        var history = new PriceHistory();
        history.Follow(readings);

        for (var tick = 1; tick <= 3; tick++)
        {
            readings.ShowTheGoods(tick, GoodsPricedAt(7 + tick));
            history.Record(tick);
        }

        var points = new ChartPoint[3];
        Assert.Multiple(() =>
        {
            Assert.That(history.CopyPointsTo(points), Is.EqualTo(3));
            Assert.That(points.Select(point => point.Tick), Is.EqualTo(new long[] { 1, 2, 3 }).AsCollection);
            Assert.That(points[2].Value, Is.EqualTo(10).Within(0.001));
        });
    }

    /// <summary>A history that follows no readings yet says so rather than recording silently.</summary>
    [Test]
    public void Record_BeforeItFollowsAnyReadings_IsRefused()
    {
        var history = new PriceHistory();

        Assert.That(() => history.Record(tick: 1), Throws.InvalidOperationException);
    }

    private static GameReadings NewReadings() =>
        new(PublicationHandover<long>.MinimumBufferCount, Goods, Kinds, UpgradeCosts);

    // A tick's goods with the shown good priced at what the test asks for; the others never move, so a point
    // in the series can only have come from the good the screen shows.
    private static GoodRow[] GoodsPricedAt(int price) =>
    [
        new() { Stock = 10, Price = price },
        new() { Stock = 20, Price = 1 },
        new() { Stock = 30, Price = 1 },
    ];
}
