// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// Selling stock into the market: the coins a sale pays, the stock it takes, what it does to the price of
/// the good it sold, and the sales the game refuses. Tools are what these tests sell: nothing consumes a
/// tool and the only workshop that makes one takes a dozen ticks over it, so the stock a test puts there is
/// the stock the sale sees.
/// </summary>
[TestFixture]
internal sealed class SellingTests
{
    private static readonly NamespacedId Tool = new("idle:tool");

    [Test]
    public void Sell_OnTheVeryFirstTickOfARun_PaysTheRestingPrice()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetStock(Tool, 10);

        game.Sell(Tool, 10);
        game.Advance(1);

        Assert.That(game.Coins, Is.EqualTo(DMath.Scale(10, game.Good(Tool).RestingPrice)));
    }

    [Test]
    public void Sell_OfStockTheGameHolds_PaysTheCurrentPriceAndTakesTheStock()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Tool, 100);
        var price = game.Price(Tool);

        game.Sell(Tool, 40);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Coins, Is.EqualTo(DMath.Scale(40, price)));
            Assert.That(game.Stock(Tool), Is.EqualTo(60));
        });
    }

    [Test]
    public void Sell_OfStockTheGameHolds_TalliesWhatWasSoldAndEarned()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Tool, 100);
        var price = game.Price(Tool);

        game.Sell(Tool, 7);
        game.Sell(Tool, 3);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Sold(Tool), Is.EqualTo(10));
            Assert.That(game.Earned(Tool), Is.EqualTo(game.Coins));

            // The second sale was paid at the price the first one left behind, so ten units sold in two
            // sales earn less than ten sold at the opening price.
            Assert.That(game.Earned(Tool), Is.LessThan(DMath.Scale(10, price)));
        });
    }

    [Test]
    public void Sell_OfAGoodInQuantity_PushesItsPriceDown()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Tool, 100);
        var price = game.Price(Tool);

        game.Sell(Tool, 20);
        game.Advance(1);

        Assert.That(game.Price(Tool), Is.LessThan(price));
    }

    [Test]
    public void Sell_OfFarMoreThanTheMarketCanBear_SinksThePriceToTheFloorAndNoFurther()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        // A count far past the units that put the price on its floor: the whole count times the impact of a
        // unit is more than a price can hold, so a market that multiplied it out would fail the tick.
        game.SetStock(Tool, 1_000_000_000_000);
        var tool = game.Good(Tool);

        game.Sell(Tool, 1_000_000_000_000);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Price(Tool), Is.LessThan(tool.RestingPrice));
            Assert.That(game.Price(Tool), Is.AtLeast(tool.FloorPrice));
        });
    }

    [Test]
    public void Sell_OfMoreThanTheGameHolds_IsRefusedAndPaysNothing()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Tool, 5);

        game.Sell(Tool, 6);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Refusal(), Is.EqualTo(IdleModule.NotInStock));
            Assert.That(game.Coins, Is.Zero);
            Assert.That(game.Stock(Tool), Is.EqualTo(5));
        });
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Sell_OfNoUnitsAtAll_IsRefused(long count)
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Tool, 5);

        game.Sell(Tool, count);
        game.Advance(1);

        Assert.That(game.Refusal(), Is.EqualTo(IdleModule.NoUnitsSold));
    }

    [Test]
    public void Sell_OfAGoodTheContentDoesNotHold_IsRefused()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        game.Advance(1);

        game.SellRow(good: 99, count: 1);
        game.Advance(1);

        Assert.That(game.Refusal(), Is.EqualTo(IdleModule.NoSuchGood));
    }

    [Test]
    public void World_HavingEarnedMoreThanTheCeilingAllows_FailsItsInvariant()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Tool, 10);
        game.Sell(Tool, 10);
        game.Advance(1);

        game.SetEarned(Tool, DMath.Scale(10, game.Good(Tool).CeilingPrice) + 11);

        Assert.That(() => game.Advance(1), Throws.TypeOf<InvariantFailedException>());
    }
}
