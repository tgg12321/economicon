// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// What a run of the game reports about itself: its coins, the stock of every good the content holds and how
/// many workshops are standing, each as a series a tick records, so a run can be read without a window.
/// </summary>
[TestFixture]
internal sealed class ReportingTests
{
    private static readonly NamespacedId Ore = new("idle:ore");

    [Test]
    public void Run_OfAGameThatSoldSomething_ReportsTheCoinsItHolds()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Ore, 100);
        game.Sell(Ore, 40);

        game.Advance(1);

        Assert.That(game.Metric("idle:coins"), Is.EqualTo(game.Coins).And.GreaterThan(0));
    }

    [Test]
    public void Run_OfAGame_ReportsTheStockOfEveryGood()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetStock(Ore, 42);

        game.Advance(1);

        Assert.That(game.Metric("idle:stock.idle.ore"), Is.EqualTo(game.Stock(Ore)));
    }

    [Test]
    public void Run_OfAGame_ReportsHowManyWorkshopsStand()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.Advance(1);

        // One of each kind of workshop the game's own pack founds a run with.
        Assert.That(game.Metric("idle:workshops.standing"), Is.EqualTo(3));
    }
}
