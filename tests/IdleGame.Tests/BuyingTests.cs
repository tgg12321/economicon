// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// Buying another workshop: what it costs, what it leaves standing, and the four ways a world refuses one.
/// </summary>
[TestFixture]
internal sealed class BuyingTests
{
    private static readonly NamespacedId Digsite = new("idle:digsite");
    private static readonly NamespacedId Pressworks = new("idle:pressworks");
    private static readonly NamespacedId Ore = new("idle:ore");

    [Test]
    public void Buy_WithEnoughCoins_StandsAnotherWorkshopAndTakesItsCost()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        var cost = game.NextCost(Digsite);
        var owned = game.Workshops(Digsite);
        var standing = game.Metric("idle:workshops.standing");
        game.SetCoins(cost);

        game.Buy(Digsite);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Workshops(Digsite), Is.EqualTo(owned + 1));
            // The count the kinds store keeps and the workshops really standing have to move together: a
            // purchase that only bumped the count would leave the player paying for nothing.
            Assert.That(game.Metric("idle:workshops.standing"), Is.EqualTo(standing + 1));
            Assert.That(game.Coins, Is.Zero);
        });
    }

    /// <summary>
    /// The tick a purchase is carried out at is a tick of play like any other: whatever sells itself sells in
    /// it, and the coins that sale pays go into the same purse the cost comes out of. So the purse after a buy
    /// is the cost less and the tick's own takings more, and anything reading the purse across that tick has
    /// to allow them (work/m7-idle-game/plan.json, T14). The sale is tallied per good as well as paid into the
    /// purse, which is what lets the two halves be told apart here.
    /// </summary>
    [Test]
    public void Buy_OnATickThatAlsoSells_TakesItsCostAndIsPaidThatTicksSales()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.AutoSell(Ore, on: true);
        game.Advance(1);
        var cost = game.NextCost(Digsite);
        game.SetCoins(cost);
        game.SetStock(Ore, 10);
        var takings = game.Earned(Ore);

        game.Buy(Digsite);
        game.Advance(1);

        var earnedInTheBuyTick = game.Earned(Ore) - takings;
        Assert.Multiple(() =>
        {
            Assert.That(earnedInTheBuyTick, Is.GreaterThan(0), "what the tick that carried the buy earned");
            // The purse started at the cost exactly, so what is left of it is the tick's takings and nothing
            // else: the buy charged the cost the kinds table shows and not a coin more or less.
            Assert.That(game.Coins, Is.EqualTo(earnedInTheBuyTick));
        });
    }

    [Test]
    public void Buy_Again_CostsMoreThanTheOneBefore()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        var first = game.NextCost(Digsite);
        game.SetCoins(first);

        game.Buy(Digsite);
        game.Advance(1);

        Assert.That(game.NextCost(Digsite), Is.GreaterThan(first));
    }

    [Test]
    public void Buy_WithTooFewCoins_IsRefusedAndChangesNothing()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        var standing = game.Workshops(Digsite);
        game.SetCoins(game.NextCost(Digsite) - 1);
        var purse = game.Coins;

        game.Buy(Digsite);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Refusal(), Is.EqualTo(IdleModule.TooFewCoins));
            Assert.That(game.Workshops(Digsite), Is.EqualTo(standing));
            Assert.That(game.Coins, Is.EqualTo(purse));
        });
    }

    [Test]
    public void Buy_OfAKindNoPackHolds_IsRefused()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);
        game.SetCoins(1_000_000);

        game.BuyRow(99);
        game.Advance(1);

        Assert.That(game.Refusal(), Is.EqualTo(IdleModule.NoSuchWorkshop));
    }

    [Test]
    public void Buy_PastTheKindsLimit_IsRefused()
    {
        using var game = new IdleWorld(IdleWorld.Content(IdleWorld.Pack("odd-workshops")), guardsItsStores: false);
        game.Advance(1);
        game.SetCoins(1_000_000);

        game.Buy(Pressworks);
        game.Advance(1);

        Assert.That(game.Refusal(), Is.EqualTo(IdleModule.NoRoomForMore));
    }

    [Test]
    public void Buy_UnderAPackThatChangesTheCostCurve_CostsWhatThePackSays()
    {
        using var game = new IdleWorld(IdleWorld.Content(IdleWorld.Pack("odd-workshops")), guardsItsStores: false);
        game.Advance(1);
        var first = game.NextCost(Digsite);
        game.SetCoins(first);

        game.Buy(Digsite);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(1_000));
            Assert.That(game.NextCost(Digsite), Is.EqualTo(3_000));
        });
    }
}
