// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using Economicon.UI;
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
    /// <summary>The first column of every row, which is the name content gave what the row is of.</summary>
    private const int NameColumn = 0;

    [Test]
    public void ShowThePurse_OfAPublishedTick_GivesTheCoinsTheGameHasToSpend()
    {
        var readings = AGameOfThreeOfEach.Readings();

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
        var readings = AGameOfThreeOfEach.Readings();

        var moved = readings.ShowTheGoods(tick: 4, SomeGoods());

        Assert.Multiple(() =>
        {
            Assert.That(readings.Goods.RowCount, Is.EqualTo(AGameOfThreeOfEach.Goods.Length));
            Assert.That(readings.Goods.Whole(row: 1, column: 1), Is.EqualTo(20), "the stock of the second");
            Assert.That(
                readings.Goods.FixedPoint(row: 1, column: 2),
                Is.EqualTo((Fixed64)7),
                "the price of the second");
            Assert.That(moved, Is.EqualTo(AGameOfThreeOfEach.Goods.Length), "every row is new, so every row moved");
        });
    }

    [Test]
    public void ShowTheKinds_OfAPublishedTick_GivesHowManyStandAndWhatTheNextOneCosts()
    {
        var readings = AGameOfThreeOfEach.Readings();

        readings.ShowTheKinds(tick: 4, SomeKinds());

        Assert.Multiple(() =>
        {
            Assert.That(readings.Kinds.RowCount, Is.EqualTo(AGameOfThreeOfEach.Kinds.Length));
            Assert.That(readings.Kinds.Whole(row: 0, column: 1), Is.EqualTo(500), "the digsites standing");
            Assert.That(readings.Kinds.Whole(row: 0, column: 2), Is.EqualTo(64), "what the next one costs");
        });
    }

    [Test]
    public void ShowTheUpgrades_OfAPublishedTick_GivesEachWithItsCostAndWhetherItIsBought()
    {
        var readings = AGameOfThreeOfEach.Readings();

        readings.ShowTheUpgrades(tick: 4, SomeUpgrades(boughtRow: 1));

        Assert.Multiple(() =>
        {
            Assert.That(readings.Upgrades.RowCount, Is.EqualTo(AGameOfThreeOfEach.Upgrades.Length));
            Assert.That(
                readings.Upgrades.Whole(row: 1, column: 1),
                Is.EqualTo(AGameOfThreeOfEach.Upgrades[1].Cost),
                "what the second upgrade costs");
            Assert.That(GameReadings.WasBought(SomeUpgrades(boughtRow: 1)[1]), Is.True);
            Assert.That(GameReadings.WasBought(SomeUpgrades(boughtRow: 1)[0]), Is.False);
        });
    }

    /// <summary>
    /// Every row of the three lists names what it is, in the wording content gave that good, kind of
    /// workshop or upgrade: the name is the first column of the row, so a screen bound to the list shows it
    /// without the game's code knowing any of those names. The bug this catches is a table of bare numbers.
    /// </summary>
    [Test]
    public void Show_OfAPublishedTick_NamesEveryRowAsTheContentDid()
    {
        var readings = AGameOfThreeOfEach.Readings();

        readings.ShowTheGoods(tick: 4, SomeGoods());
        readings.ShowTheKinds(tick: 4, SomeKinds());
        readings.ShowTheUpgrades(tick: 4, SomeUpgrades(boughtRow: 1));

        Assert.Multiple(() =>
        {
            Assert.That(readings.Goods.Text(row: 2, NameColumn).ToString(), Is.EqualTo(AGameOfThreeOfEach.Goods[2]));
            Assert.That(readings.Kinds.Text(row: 0, NameColumn).ToString(), Is.EqualTo(AGameOfThreeOfEach.Kinds[0]));
            Assert.That(
                readings.Upgrades.Text(row: 1, NameColumn).ToString(), Is.EqualTo(AGameOfThreeOfEach.Upgrades[1].Name));
        });
    }

    /// <summary>
    /// The name column is a column of text and the ones beside it are not, which is what a screen goes by
    /// when it builds a cell: a column read as the wrong kind would draw the characters of a number.
    /// </summary>
    [Test]
    public void Show_OfAPublishedTick_ReadsTheNameAsTextAndTheRestAsNumbers()
    {
        var readings = AGameOfThreeOfEach.Readings();

        readings.ShowTheGoods(tick: 4, SomeGoods());

        Assert.Multiple(() =>
        {
            Assert.That(readings.Goods.KindOf(NameColumn), Is.EqualTo(ColumnKind.Text));
            Assert.That(readings.Goods.KindOf(1), Is.EqualTo(ColumnKind.Whole));
            Assert.That(readings.Goods.KindOf(2), Is.EqualTo(ColumnKind.FixedPoint));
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
        var readings = AGameOfThreeOfEach.Readings();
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
                readings.Goods.Whole(row: 0, column: 1),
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
        var readings = AGameOfThreeOfEach.Readings();
        readings.ShowTheGoods(tick: 4, SomeGoods());
        var moved = SomeGoods();
        moved[2].Stock += 1;

        Assert.That(readings.ShowTheGoods(tick: 5, moved), Is.EqualTo(1));
    }

    [Test]
    public void ShowThePurse_OfATickWhereTheCoinsStoodStill_ReportsNothingMoved()
    {
        var readings = AGameOfThreeOfEach.Readings();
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
        var readings = AGameOfThreeOfEach.Readings();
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

    // A tick's goods as a publication hands them over: the name content gave each, stock in tens and a price
    // in whole coins, each good different from the next so a row that moved cannot be mistaken for its
    // neighbour.
    private static GoodRow[] SomeGoods() =>
    [
        new() { Name = CellWords.Of(AGameOfThreeOfEach.Goods[0]), Stock = 10, Price = 3 },
        new() { Name = CellWords.Of(AGameOfThreeOfEach.Goods[1]), Stock = 20, Price = 7 },
        new() { Name = CellWords.Of(AGameOfThreeOfEach.Goods[2]), Stock = 30, Price = 11 },
    ];

    // A thousand workshops over the three kinds, which is the normal game the frame budget is stated at.
    private static KindRow[] SomeKinds() =>
    [
        new() { Name = CellWords.Of(AGameOfThreeOfEach.Kinds[0]), Standing = 500, NextCost = 64 },
        new() { Name = CellWords.Of(AGameOfThreeOfEach.Kinds[1]), Standing = 300, NextCost = 128 },
        new() { Name = CellWords.Of(AGameOfThreeOfEach.Kinds[2]), Standing = 200, NextCost = 256 },
    ];

    private static UpgradeRow[] SomeUpgrades(int boughtRow)
    {
        var rows = new UpgradeRow[AGameOfThreeOfEach.Upgrades.Length];
        for (var row = 0; row < rows.Length; row++)
        {
            rows[row].Name = CellWords.Of(AGameOfThreeOfEach.Upgrades[row].Name);
            rows[row].Cost = AGameOfThreeOfEach.Upgrades[row].Cost;
            rows[row].Bought = row == boughtRow ? 1 : 0;
        }

        return rows;
    }
}
