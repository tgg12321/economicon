// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// The game gives the same result wherever it runs: the same seed and content twice, and however many
/// threads its systems were split over.
/// </summary>
[TestFixture]
internal sealed class IdleDeterminismTests
{
    [Test]
    public void Run_OfTheSameSeedTwice_EndsOnTheSameHash()
    {
        var first = HashAfter(threads: 1);
        var second = HashAfter(threads: 1);

        Assert.That(second, Is.EqualTo(first));
    }

    [TestCase(2)]
    [TestCase(8)]
    [TestCase(32)]
    public void Run_OverSeveralThreads_EndsOnTheHashOfOne(int threads)
    {
        Assert.That(HashAfter(threads), Is.EqualTo(HashAfter(threads: 1)));
    }

    [Test]
    public void World_OfTheManyWorkshopsPack_StandsAThousandWorkshops()
    {
        using var game = ManyWorkshops(threads: 1);

        game.Advance(1);

        Assert.That(game.World.Entities.LiveCount, Is.EqualTo(1_000));
    }

    private static ulong HashAfter(int threads)
    {
        using var game = ManyWorkshops(threads);
        game.Advance(64);
        return game.World.FinalStateHash();
    }

    private static IdleWorld ManyWorkshops(int threads) =>
        new(IdleWorld.Content(IdleWorld.Pack("many")), threads: threads, mostLiveEntityIds: 1_024);
}
