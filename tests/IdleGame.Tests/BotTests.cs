// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// What the two bots do when they are given the game: they reach it only through the commands a player
/// sends, the greedy one plays it well enough to buy and to start over, and the random one may ask for
/// anything at all without the game losing count of a unit or a coin.
/// </summary>
[TestFixture]
internal sealed class BotTests
{
    private static readonly NamespacedId Ore = new("idle:ore");
    private static readonly NamespacedId Plate = new("idle:plate");
    private static readonly NamespacedId Tool = new("idle:tool");
    private static readonly NamespacedId Digsite = new("idle:digsite");
    private static readonly NamespacedId NewVenture = new("idle:new-venture");

    [Test]
    public void GreedyBot_Playing_SellsOnlyTheGoodsNoRecipeUses()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        var bot = new GreedyBot(game.World, game.Defs);

        game.Advance(200, bot.Play);

        Assert.Multiple(() =>
        {
            Assert.That(game.Sold(Tool), Is.Positive, "the greedy bot sold no tools");
            Assert.That(game.Sold(Ore), Is.Zero, "the greedy bot sold ore its own presses need");
            Assert.That(game.Sold(Plate), Is.Zero, "the greedy bot sold plates its own toolworks need");
        });
    }

    [Test]
    public void GreedyBot_WithCoinsFromItsSales_BuysTheCheapestWorkshopItCanAfford()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        var bot = new GreedyBot(game.World, game.Defs);

        game.Advance(200, bot.Play);

        Assert.That(game.Workshops(Digsite), Is.GreaterThan(1), "the greedy bot bought no digsite");
    }

    [Test]
    public void GreedyBot_PlayingLongEnough_StartsTheRunOver()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        var bot = new GreedyBot(game.World, game.Defs);

        game.Advance(2_000, bot.Play);

        Assert.That(game.TimesRestarted(NewVenture), Is.Positive, "the greedy bot never started over");
    }

    [Test]
    public void RandomBot_AskingForAnything_LeavesTheBooksAddingUp()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        var bot = new RandomBot(game.World, game.Defs);

        game.Advance(500, bot.Play);

        Books.AssertTheRunAddsUp(game);
    }

    [Test]
    public void RandomBot_AskingForRowsNoContentHolds_IsRefused()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        var bot = new RandomBot(game.World, game.Defs);

        game.Advance(500, bot.Play);

        Assert.That(game.Refusals, Is.Positive, "the random bot was refused nothing");
    }
}
