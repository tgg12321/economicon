// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// What the game may never hold: less than nothing of a good or of its coins, and more of either than a count
/// can carry. The first is a rule the world checks as it runs, the second fails the tick that would wrap.
/// </summary>
[TestFixture]
internal sealed class NothingOwedTests
{
    private static readonly NamespacedId Ore = new("idle:ore");

    [Test]
    public void World_HoldingLessThanNothingOfAGood_FailsItsInvariant()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);

        game.SetStock(Ore, -1);

        Assert.That(() => game.Advance(1), Throws.TypeOf<InvariantFailedException>());
    }

    [Test]
    public void World_HoldingLessThanNothingInCoins_FailsItsInvariant()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);

        game.SetCoins(-1);

        Assert.That(() => game.Advance(1), Throws.TypeOf<InvariantFailedException>());
    }

    [Test]
    public void Workshop_WhoseOutputWouldNotFitTheCount_FailsTheWorldRatherThanWrapping()
    {
        // Four ticks in, the digsite is one tick from the end of its first run, and the pressworks has
        // nothing in stock to start on, so nothing else takes or adds ore on the tick that follows.
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(4);

        game.SetStock(Ore, long.MaxValue);

        // The engine makes a system that overflows a rule of its own, so the tick fails the world outright.
        Assert.That(
            () => game.Advance(1),
            Throws.TypeOf<InvariantFailedException>().With.InnerException.TypeOf<OverflowException>());
    }
}
