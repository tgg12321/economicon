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
