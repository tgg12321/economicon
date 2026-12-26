// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace IdleGame.Presentation.Tests;

/// <summary>
/// The game as a screen reads it: the purse, the goods, the kinds of workshop and the upgrades, filled from
/// the rows the game published and reporting as changed only what really moved. The rows are handed in here
/// as the publication hands them to a frame, so what is tested is what a frame does with them.
/// </summary>
/// <remarks>The allocation test reads a counter of its own thread, so the fixture runs on its own.</remarks>
[TestFixture]
[NonParallelizable]
internal sealed class GameReadingsTests
{
    /// <summary>The goods, kinds and upgrades of a game this size, which is the committed pack's shape.</summary>
    private const int Goods = 3;
    private const int Kinds = 3;

    /// <summary>What the upgrades of this game cost, which their defs say and no tick changes.</summary>
    private static readonly long[] UpgradeCosts = [500, 200, 1_000];

    [Test]
    public void ShowThePurse_OfAPublishedTick_GivesTheCoinsTheGameHasToSpend()
    {
        var readings = NewReadings();

        var moved = readings.ShowThePurse(tick: 4, [1_234]);

        Assert.Multiple(() =>
        {
            Assert.That(readings.Purse, Is.EqualTo(1_234));
            Assert.That(readings.ShownTick, Is.EqualTo(4));
            Assert.That(moved, Is.EqualTo(1), "the purse moved and was reported");
        });
    }

    [Test]
    public void ShowTheGoods_OfAPublishedTick_GivesTheStockAndPriceOfEachOfThem()
    {
        var readings = NewReadings();

        var moved = readings.ShowTheGoods(tick: 4, SomeGoods());

        Assert.Multiple(() =>
        {
            Assert.That(readings.Goods.RowCount, Is.EqualTo(Goods));
            Assert.That(readings.Goods.Whole(row: 1, column: 0), Is.EqualTo(20), "the stock of the second");
            Assert.That(
                readings.Goods.FixedPoint(row: 1, column: 1),
                Is.EqualTo((Fixed64)7),
                "the price of the second");
            Assert.That(moved, Is.EqualTo(Goods), "every row is new, so every row moved");
        });
    }

    [Test]
    public void ShowTheKinds_OfAPublishedTick_GivesHowManyStandAndWhatTheNextOneCosts()
    {
        var readings = NewReadings();

        readings.ShowTheKinds(tick: 4, SomeKinds());

        Assert.Multiple(() =>
        {
            Assert.That(readings.Kinds.RowCount, Is.EqualTo(Kinds));
            Assert.That(readings.Kinds.Whole(row: 0, column: 0), Is.EqualTo(500), "the digsites standing");
            Assert.That(readings.Kinds.Whole(row: 0, column: 1), Is.EqualTo(64), "what the next one costs");
        });
    }

    [Test]
    public void ShowTheUpgrades_OfAPublishedTick_GivesEachWithItsCostAndWhetherItIsBought()
    {
        var readings = NewReadings();

        readings.ShowTheUpgrades(tick: 4, SomeUpgrades(boughtRow: 1));

        Assert.Multiple(() =>
        {
            Assert.That(readings.Upgrades.RowCount, Is.EqualTo(UpgradeCosts.Length));
            Assert.That(
                readings.Upgrades.Whole(row: 1, column: 0),
                Is.EqualTo(UpgradeCosts[1]),
                "what the second upgrade costs");
            Assert.That(GameReadings.WasBought(SomeUpgrades(boughtRow: 1)[1]), Is.True);
            Assert.That(GameReadings.WasBought(SomeUpgrades(boughtRow: 1)[0]), Is.False);
        });
    }

    /// <summary>
    /// A frame drawing a publication the readings already show fills nothing and reports nothing: a tick
    /// publishes one set of rows, so the values a screen reads stay as that publication left them and a
    /// widget already written is never written again (.claude/rules/performance.md: nothing per frame).
    /// </summary>
    [Test]
    public void Show_OfATickAlreadyShown_KeepsWhatThatTickPublishedAndReportsNothing()
    {
        var readings = NewReadings();
        readings.ShowThePurse(tick: 4, [1_234]);
        readings.ShowTheGoods(tick: 4, SomeGoods());
        var later = SomeGoods();
        later[0].Stock = 99;

        Assert.Multiple(() =>
        {
            Assert.That(readings.ShowThePurse(tick: 4, [5_678]), Is.Zero);
            Assert.That(readings.Purse, Is.EqualTo(1_234), "a tick already shown filled the purse again");
            Assert.That(readings.ShowTheGoods(tick: 4, later), Is.Zero);
            Assert.That(
                readings.Goods.Whole(row: 0, column: 0),
                Is.EqualTo(10),
                "a tick already shown filled the goods again");
        });
    }

    /// <summary>
    /// The next publication reports only what moved in it: a screen writing a row that stands still is a
    /// screen laying itself out again for nothing.
    /// </summary>
    [Test]
    public void ShowTheGoods_OfATickWhereOneRowMoved_ReportsThatRowAlone()
    {
        var readings = NewReadings();
        readings.ShowTheGoods(tick: 4, SomeGoods());
        var moved = SomeGoods();
        moved[2].Stock += 1;

        Assert.That(readings.ShowTheGoods(tick: 5, moved), Is.EqualTo(1));
    }

    [Test]
    public void ShowThePurse_OfATickWhereTheCoinsStoodStill_ReportsNothingMoved()
    {
        var readings = NewReadings();
        readings.ShowThePurse(tick: 4, [1_234]);

        Assert.That(readings.ShowThePurse(tick: 5, [1_234]), Is.Zero);
    }

    /// <summary>
    /// Filling the view model allocates nothing, at the thousand workshops the frame budget is stated at
    /// (work/m7-idle-game/goal.md, <c>Performance</c>): a garbage collection is a hitch, and these four fills
    /// are what every frame of the game does with what the simulation published.
    /// </summary>
    [Test]
    public void Show_OfAWarmedViewAtAThousandWorkshops_AllocatesNoBytes()
    {
        var readings = NewReadings();
        var goods = SomeGoods();
        var kinds = SomeKinds();
        var upgrades = SomeUpgrades(boughtRow: 1);
        var purse = new long[] { 1_234 };

        var bytes = Allocation.Measure(warmUpRuns: 16, measuredRuns: 32, run =>
        {
            readings.ShowThePurse(run, purse);
            readings.ShowTheGoods(run, goods);
            readings.ShowTheKinds(run, kinds);
            readings.ShowTheUpgrades(run, upgrades);
        });

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);

            // The kinds of the measured fill are the thousand workshops the budget names.
            Assert.That(
                kinds[0].Standing + kinds[1].Standing + kinds[2].Standing, Is.EqualTo(1_000));
        });
    }

    private static GameReadings NewReadings() =>
        new(PublicationHandover<long>.MinimumBufferCount, Goods, Kinds, UpgradeCosts);

    // A tick's goods: stock in tens and a price in whole coins, each good different from the next so a row
    // that moved cannot be mistaken for its neighbour.
    private static GoodRow[] SomeGoods() =>
    [
        new() { Stock = 10, Price = 3 },
        new() { Stock = 20, Price = 7 },
        new() { Stock = 30, Price = 11 },
    ];

    // A thousand workshops over the three kinds, which is the normal game the frame budget is stated at.
    private static KindRow[] SomeKinds() =>
    [
        new() { Standing = 500, NextCost = 64 },
        new() { Standing = 300, NextCost = 128 },
        new() { Standing = 200, NextCost = 256 },
    ];

    private static UpgradeRow[] SomeUpgrades(int boughtRow)
    {
        var rows = new UpgradeRow[UpgradeCosts.Length];
        for (var row = 0; row < rows.Length; row++)
        {
            rows[row].Cost = UpgradeCosts[row];
            rows[row].Bought = row == boughtRow ? 1 : 0;
        }

        return rows;
    }
}
