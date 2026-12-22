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

    [Test]
    public void Run_OverEightThreads_EndsOnTheHashOfOne()
    {
        Assert.That(HashAfter(threads: 8), Is.EqualTo(HashAfter(threads: 1)));
    }

    private static ulong HashAfter(int threads)
    {
        using var game = new IdleWorld(IdleWorld.Content(IdleWorld.Pack("chain")), threads: threads);
        game.Advance(64);
        return game.World.FinalStateHash();
    }
}
