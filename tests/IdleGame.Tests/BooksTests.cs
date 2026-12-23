// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// What a run's books have to say at any point in it: the game tallies every unit a workshop made, every
/// unit another workshop used, and every coin a purchase spent, so the stock and the coins it holds can be
/// traced back to where they came from. A restart clears the books with the run they belong to.
/// </summary>
[TestFixture]
internal sealed class BooksTests
{
    private static readonly NamespacedId Ore = new("idle:ore");
    private static readonly NamespacedId Digsite = new("idle:digsite");
    private static readonly NamespacedId BiggerBatches = new("idle:bigger-batches");
    private static readonly NamespacedId NewVenture = new("idle:new-venture");

    [Test]
    public void Run_OfTheWholeChain_AddsUp()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.Advance(60);

        Books.AssertTheRunAddsUp(game);
    }

    [Test]
    public void Run_ThatWorkedTheChain_TalliesWhatItMadeAndUsed()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.Advance(60);

        Assert.Multiple(() =>
        {
            Assert.That(game.Made(Ore), Is.Positive);
            Assert.That(game.Used(Ore), Is.Positive);
        });
    }

    [Test]
    public void Run_ThatBoughtAWorkshopAndAnUpgrade_CountsTheCoinsItSpent()
    {
        using var game = Selling();
        game.Advance(400);
        var cost = game.NextCost(Digsite) + game.UpgradeCost(BiggerBatches);

        game.Buy(Digsite);
        game.BuyUpgrade(BiggerBatches);
        game.Advance(1);

        Assert.That(game.Spent, Is.EqualTo(cost));
        Books.AssertTheRunAddsUp(game);
    }

    [Test]
    public void Restart_OfARunThatMadeAndSpent_StartsTheBooksEmpty()
    {
        using var game = Selling();
        game.Advance(400);
        game.Buy(Digsite);
        game.Advance(1);

        game.Restart(NewVenture);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Made(Ore), Is.Zero);
            Assert.That(game.Used(Ore), Is.Zero);
            Assert.That(game.Spent, Is.Zero);
        });
        Books.AssertTheRunAddsUp(game);
    }

    // A run earning coins as fast as the content allows: a dig that is done in the tick it starts, and its
    // ore sold into the market as it is made, so a few hundred ticks pay for a workshop and an upgrade.
    private static IdleWorld Selling()
    {
        var game = new IdleWorld(IdleWorld.Content(IdleWorld.Pack("quick")));
        game.AutoSell(Ore, on: true);
        return game;
    }
}
