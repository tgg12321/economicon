// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// Auto-sell: the standing order that sells a good's stock into the market every tick until it is switched
/// off again. Tools are the good under test because nothing the game starts with makes one for many ticks,
/// so what the stock of tools does in a tick or two is what the order did to it.
/// </summary>
[TestFixture]
internal sealed class AutoSellTests
{
    private static readonly NamespacedId Tool = new("idle:tool");
    private static readonly NamespacedId Ore = new("idle:ore");

    [Test]
    public void AutoSell_SwitchedOnForAGood_SellsItsStockEachTick()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Tool, 10);

        game.AutoSell(Tool, on: true);
        game.Advance(1);
        game.SetStock(Tool, 5);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Stock(Tool), Is.Zero);
            Assert.That(game.Sold(Tool), Is.EqualTo(15));
            Assert.That(game.Earned(Tool), Is.GreaterThan(0));
        });
    }

    [Test]
    public void AutoSell_LeftOff_SellsNothing()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Tool, 10);

        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Stock(Tool), Is.EqualTo(10));
            Assert.That(game.Sold(Tool), Is.Zero);
        });
    }

    [Test]
    public void AutoSell_SwitchedOffAgain_StopsSellingThatGood()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Tool, 10);
        game.AutoSell(Tool, on: true);
        game.Advance(1);
        var sold = game.Sold(Tool);

        game.AutoSell(Tool, on: false);
        game.SetStock(Tool, 7);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Stock(Tool), Is.EqualTo(7));
            Assert.That(game.Sold(Tool), Is.EqualTo(sold));
        });
    }

    [Test]
    public void AutoSell_SwitchedOnForOneGood_LeavesTheOthersInStock()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Tool, 10);
        game.SetStock(Ore, 10);

        game.AutoSell(Tool, on: true);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Stock(Tool), Is.Zero);
            Assert.That(game.Sold(Ore), Is.Zero);
        });
    }

    [Test]
    public void AutoSell_OfAGoodTheContentDoesNotHold_IsRefused()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);

        game.AutoSellRow(99, on: true);
        game.Advance(1);

        Assert.That(game.Refusal(), Is.EqualTo(IdleModule.NoSuchGood));
    }
}
