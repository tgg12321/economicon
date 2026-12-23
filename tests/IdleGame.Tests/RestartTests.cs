// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// Starting over: what the game refuses until a run has earned enough, what a restart clears away, and the
/// bonus every run after it is built on.
/// </summary>
[TestFixture]
internal sealed class RestartTests
{
    private static readonly NamespacedId NewVenture = new("idle:new-venture");
    private static readonly NamespacedId Ore = new("idle:ore");
    private static readonly NamespacedId Tool = new("idle:tool");
    private static readonly NamespacedId DigSite = new("idle:digsite");
    private static readonly NamespacedId BiggerBatches = new("idle:bigger-batches");

    [Test]
    public void Restart_BeforeTheRunHasEarnedEnough_IsRefusedAndChangesNothing()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetCoins(5_000);

        game.Restart(NewVenture);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Refusal(), Is.EqualTo(IdleModule.TooLittleEarned));
            Assert.That(game.TimesRestarted(NewVenture), Is.Zero);
            Assert.That(game.Coins, Is.EqualTo(5_000));
        });
    }

    [Test]
    public void Restart_OfARowNoRestartHolds_IsRefused()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.RestartRow(7);
        game.Advance(1);

        Assert.That(game.Refusal(), Is.EqualTo(IdleModule.NoSuchRestart));
    }

    [Test]
    public void Restart_WhenTheRunHasEarnedEnough_ClearsTheRunAndCountsItself()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        EarnEnoughToStartOver(game);
        game.BuyUpgrade(BiggerBatches);
        game.Buy(DigSite);
        game.Advance(1);
        game.SetStock(Ore, 40);

        game.Restart(NewVenture);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.TimesRestarted(NewVenture), Is.EqualTo(1));
            Assert.That(game.Coins, Is.Zero);
            Assert.That(game.Stock(Ore), Is.Zero);
            Assert.That(game.Earned(Tool), Is.Zero);
            Assert.That(game.Sold(Tool), Is.Zero);
            Assert.That(game.Upgraded(BiggerBatches), Is.False);
            Assert.That(game.Workshops(DigSite), Is.EqualTo(1));
            Assert.That(game.NextCost(DigSite), Is.EqualTo(17));
        });
    }

    [Test]
    public void Restart_Once_LeavesEveryRunAfterItMakingOneMore()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        EarnEnoughToStartOver(game);
        var made = game.RunOutput(DigSite);

        game.Restart(NewVenture);
        game.Advance(1);

        Assert.That(game.RunOutput(DigSite), Is.EqualTo(made + 1));
    }

    [Test]
    public void Restart_Twice_AddsTheBonusOnceForEachTimeItWasTaken()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        EarnEnoughToStartOver(game);
        var made = game.RunOutput(DigSite);
        game.Restart(NewVenture);
        game.Advance(1);

        EarnEnoughToStartOver(game);
        game.Restart(NewVenture);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.TimesRestarted(NewVenture), Is.EqualTo(2));
            Assert.That(game.RunOutput(DigSite), Is.EqualTo(made + 2));
        });
    }

    [Test]
    public void Restart_OnATickTheWorkshopsDeliverOn_PutsNothingInTheClearedStock()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        EarnEnoughToStartOver(game);
        game.Advance(DeliveryTick - 1);

        game.Restart(NewVenture);
        game.Advance(1);

        Assert.That(game.Stock(Ore), Is.Zero);
    }

    [Test]
    public void Restart_OnTheSameTickAWorkshopIsBought_LeavesStandingOnlyTheWorkshopsItOwns()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        EarnEnoughToStartOver(game);
        game.SetCoins(10_000);

        game.Buy(DigSite);
        game.Restart(NewVenture);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.TimesRestarted(NewVenture), Is.EqualTo(1));
            Assert.That(game.Workshops(DigSite), Is.EqualTo(1));
            Assert.That(game.Standing, Is.EqualTo(game.StartingWorkshops()));
        });
    }

    [Test]
    public void Restart_OnTheFirstTickOfTheGame_StandsTheStartingWorkshopsOnce()
    {
        using var game = new IdleWorld(IdleWorld.Content(IdleWorld.Pack("free-restart")));

        game.Restart(NewVenture);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.TimesRestarted(NewVenture), Is.EqualTo(1));
            Assert.That(game.Standing, Is.EqualTo(game.StartingWorkshops()));
        });
    }

    // The first tick the digsite the game starts with hands over its ore: the restart has to land on one, or
    // the test would pass even if the fleet of the run that just ended still worked the tick it was cleared on.
    private const int DeliveryTick = 4;

    // A run earns the threshold the fastest way a test can: it sells tools the test puts in the stockroom,
    // at the price the content rests them at. Nothing is set behind the game's back but the stock itself.
    private static void EarnEnoughToStartOver(IdleWorld game)
    {
        game.SetStock(Tool, 10);
        game.Sell(Tool, 10);
        game.Advance(1);
        Assert.That(game.Earned(Tool), Is.GreaterThanOrEqualTo(game.RestartThreshold(NewVenture)));
    }
}
