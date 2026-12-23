// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// The market the game sells into: a price per good that opens at rest, falls as the good is sold, recovers
/// towards rest over the ticks that follow, drifts by a little on every one of them, and never leaves the
/// band its def gives.
/// </summary>
[TestFixture]
internal sealed class MarketTests
{
    private static readonly NamespacedId Ore = new("idle:ore");
    private static readonly NamespacedId Tool = new("idle:tool");

    [Test]
    public void Market_WhenTheGameOpens_PricesAGoodAtRest()
    {
        // Before the first tick: the market is open as soon as the content is loaded, so a sale on tick zero
        // is paid at the resting price rather than at nothing.
        using var game = new IdleWorld(IdleWorld.Content());

        Assert.That(game.Price(Ore), Is.EqualTo(game.Good(Ore).RestingPrice));
    }

    [Test]
    public void Market_OverTheTicksAfterAPriceFalls_RecoversTowardsRest()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        var ore = game.Good(Ore);
        game.SetPrice(Ore, ore.FloorPrice);

        game.Advance(60);

        Assert.That(
            game.Price(Ore),
            Is.GreaterThan((ore.FloorPrice + ore.RestingPrice) / (Fixed64)2).And.AtMost(ore.CeilingPrice));
    }

    [Test]
    public void Market_OverALongRun_HoldsEveryPriceInsideItsBand()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.Advance(512);

        Assert.Multiple(() =>
        {
            Assert.That(game.Price(Ore), Is.InRange(game.Good(Ore).FloorPrice, game.Good(Ore).CeilingPrice));
            Assert.That(game.Price(Tool), Is.InRange(game.Good(Tool).FloorPrice, game.Good(Tool).CeilingPrice));
        });
    }

    [Test]
    public void Market_OverTheTicksOfARun_DriftsThePriceOffRest()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.Advance(32);

        Assert.That(game.Price(Ore), Is.Not.EqualTo(game.Good(Ore).RestingPrice));
    }

    [Test]
    public void Market_WhateverThreadsItsChunksRanOn_DriftsThePriceTheSameWay()
    {
        Assert.That(PricesAfter(seed: 7, threads: 8, ticks: 32), Is.EqualTo(PricesAfter(7, 1, 32)));
    }

    [Test]
    public void Market_UnderAnotherSeed_DriftsThePriceAnotherWay()
    {
        Assert.That(PricesAfter(seed: 7, threads: 1, ticks: 32), Is.Not.EqualTo(PricesAfter(8, 1, 32)));
    }

    [Test]
    public void Market_OfAPackWhoseGoodCannotRestInItsBand_RefusesToBuildTheWorld()
    {
        var defs = IdleWorld.Content(IdleWorld.Pack("odd-market"));

        Assert.That(
            () => new IdleWorld(defs),
            Throws.TypeOf<WorldLoadException>()
                .With.Message.Contains("idle:ore").And.Message.Contains("resting price"));
    }

    // The price of every good after a run, with the market cut into a chunk per good so that the chunks of a
    // tick, and the stream each draws its drift from, are what the threads are shared out over.
    private static Fixed64[] PricesAfter(ulong seed, int threads, int ticks)
    {
        using var game = new IdleWorld(IdleWorld.Content(), seed: seed, threads: threads, chunkSize: 1);
        game.Advance(ticks);
        return [game.Price(Ore), game.Price(new NamespacedId("idle:plate")), game.Price(Tool)];
    }
}
