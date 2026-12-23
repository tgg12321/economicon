// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// What a tick of the game costs in memory: nothing, however many workshops are standing. Its own fixture,
/// alone, because memory the runtime shares between threads is charged to whichever thread is calling.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WorkshopAllocationTests
{
    [Test]
    public void Tick_OverAWorldOfWorkshops_AllocatesNothing()
    {
        using var game = new IdleWorld(
            IdleWorld.Content(IdleWorld.Pack("many")),
            mostLiveEntityIds: 1_024);

        var bytes = Allocation.Measure(warmUpRuns: 16, measuredRuns: 64, _ => game.World.Advance());

        Assert.That(bytes, Is.Zero);
    }

    [Test]
    public void Tick_WithEveryUpgradeOwned_AllocatesNothing()
    {
        using var game = new IdleWorld(
            IdleWorld.Content(IdleWorld.Pack("many")),
            mostLiveEntityIds: 1_024,
            guardsItsStores: false);
        game.SetCoins(long.MaxValue / 2);
        game.BuyEveryUpgrade();
        game.Advance(1);

        var bytes = Allocation.Measure(warmUpRuns: 16, measuredRuns: 64, _ => game.World.Advance());

        Assert.That(bytes, Is.Zero);
    }

    [Test]
    [Category("Slow")]
    public void Tick_OverAHundredThousandWorkshops_AllocatesNothing()
    {
        using var game = new IdleWorld(
            IdleWorld.Content(IdleWorld.Pack("crowd")),
            mostLiveEntityIds: 128 * 1_024);

        var bytes = Allocation.Measure(warmUpRuns: 16, measuredRuns: 64, _ => game.World.Advance());

        Assert.Multiple(() =>
        {
            Assert.That(game.World.Entities.LiveCount, Is.EqualTo(100_000));
            Assert.That(bytes, Is.Zero);
        });
    }
}
