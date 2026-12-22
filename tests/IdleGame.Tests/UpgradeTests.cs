// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// Upgrades: what buying one costs, what its effects change in the game once it is owned, and the three ways
/// a world refuses one. The effects themselves are written in the base pack as rules, so these tests read
/// what the pack's effects do, not numbers this project holds in code.
/// </summary>
[TestFixture]
internal sealed class UpgradeTests
{
    private static readonly NamespacedId Ore = new("idle:ore");
    private static readonly NamespacedId Plate = new("idle:plate");
    private static readonly NamespacedId Tool = new("idle:tool");
    private static readonly NamespacedId Digsite = new("idle:digsite");
    private static readonly NamespacedId Pressworks = new("idle:pressworks");
    private static readonly NamespacedId BetterTools = new("idle:better-tools");
    private static readonly NamespacedId BiggerBatches = new("idle:bigger-batches");
    private static readonly NamespacedId BetterPrices = new("idle:better-prices");

    [Test]
    public void Buy_OfAnUpgrade_OwnsItAndTakesItsCost()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetCoins(game.UpgradeCost(BetterTools));

        game.BuyUpgrade(BetterTools);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Upgraded(BetterTools), Is.True);
            Assert.That(game.Coins, Is.Zero);
        });
    }

    [Test]
    public void Upgrade_ThatQuickensWork_FinishesARunInFewerTicks()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetCoins(game.UpgradeCost(BetterTools));
        game.SetStock(Ore, 100);

        game.BuyUpgrade(BetterTools);
        game.Advance(7);

        Assert.That(game.Stock(Plate), Is.EqualTo(1));
    }

    [Test]
    public void Work_WithoutTheUpgradeThatQuickensIt_HasPressedNothingInThoseTicks()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetStock(Ore, 100);

        game.Advance(7);

        Assert.That(game.Stock(Plate), Is.Zero);
    }

    [Test]
    public void Upgrade_WithACondition_ChangesOnlyTheKindsItHoldsFor()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetCoins(game.UpgradeCost(BetterTools));
        var quick = game.WorkTicks(Digsite);
        var slow = game.WorkTicks(Pressworks);

        game.BuyUpgrade(BetterTools);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.WorkTicks(Digsite), Is.EqualTo(quick), "the condition let it through anyway");
            Assert.That(game.WorkTicks(Pressworks), Is.LessThan(slow));
        });
    }

    [Test]
    public void Upgrade_ThatRaisesOutput_AddsMorePerRun()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetCoins(game.UpgradeCost(BiggerBatches));
        var dug = game.RunOutput(Digsite);

        game.BuyUpgrade(BiggerBatches);
        // The founding tick and the four a dig takes: one run, of a size the upgrade has raised.
        game.Advance(5);

        Assert.Multiple(() =>
        {
            Assert.That(game.RunOutput(Digsite), Is.GreaterThan(dug));
            Assert.That(game.Stock(Ore), Is.EqualTo(game.RunOutput(Digsite)));
        });
    }

    [Test]
    public void Upgrade_ThatSweetensPrices_EarnsMoreForTheSameSale()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetCoins(game.UpgradeCost(BetterPrices));

        game.BuyUpgrade(BetterPrices);
        game.Advance(1);
        var price = game.Price(Tool);
        game.SetStock(Tool, 10);
        game.Sell(Tool, 10);
        game.Advance(1);

        Assert.That(game.Earned(Tool), Is.GreaterThan(DMath.Scale(10, price)));
    }

    [Test]
    public void Upgrade_APackAddedWithNoCode_ChangesTheNumbersItsEffectsName()
    {
        using var game = new IdleWorld(
            IdleWorld.Content(IdleWorld.Pack("added-upgrade")), guardsItsStores: false);
        var added = new NamespacedId("idlegame.added-upgrade:deeper-digging");
        game.SetCoins(game.UpgradeCost(added));
        var dug = game.RunOutput(Digsite);
        var pressed = game.RunOutput(Pressworks);

        game.BuyUpgrade(added);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Upgraded(added), Is.True);
            Assert.That(game.RunOutput(Digsite), Is.EqualTo(dug + 3));
            Assert.That(game.RunOutput(Pressworks), Is.EqualTo(pressed), "the condition let it through anyway");
        });
    }

    [Test]
    public void Buy_OfAnUpgradeAlreadyOwned_IsRefusedAndChangesNothing()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetCoins(game.UpgradeCost(BetterTools) * 2);
        game.BuyUpgrade(BetterTools);
        game.Advance(1);
        var purse = game.Coins;

        game.BuyUpgrade(BetterTools);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Refusal(), Is.EqualTo(IdleModule.AlreadyUpgraded));
            Assert.That(game.Coins, Is.EqualTo(purse));
        });
    }

    [Test]
    public void Buy_OfAnUpgradeNoPackHolds_IsRefused()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetCoins(1_000_000);

        game.BuyUpgradeRow(99);
        game.Advance(1);

        Assert.That(game.Refusal(), Is.EqualTo(IdleModule.NoSuchUpgrade));
    }

    [Test]
    public void Buy_OfAnUpgradeWithTooFewCoins_IsRefusedAndChangesNothing()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.SetCoins(game.UpgradeCost(BetterTools) - 1);
        var purse = game.Coins;

        game.BuyUpgrade(BetterTools);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Refusal(), Is.EqualTo(IdleModule.TooFewCoins));
            Assert.That(game.Upgraded(BetterTools), Is.False);
            Assert.That(game.Coins, Is.EqualTo(purse));
        });
    }
}
