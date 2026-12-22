// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// How a tick's work over the standing workshops is split: into chunks of the world's chunk size, whose
/// stock changes are combined in chunk order, so the same work falls the same way however many threads run
/// it. The counts are metrics, so an agent can see the split without a window.
/// </summary>
[TestFixture]
internal sealed class WorkSplitTests
{
    [Test]
    public void Tick_OverAThousandWorkshops_SplitsThemIntoChunksOfTheWorldsChunkSize()
    {
        using var game = ManyWorkshops(threads: 1);

        game.Advance(2);

        Assert.Multiple(() =>
        {
            Assert.That(game.Metric("idle:workshops.worked"), Is.EqualTo(1_000), "not every workshop was worked");

            // A thousand workshops in chunks of the sixteen the test world is built with.
            Assert.That(game.Metric("idle:workshops.chunks"), Is.EqualTo(63), "the work was not cut into chunks");
        });
    }

    [Test]
    public void Tick_OverEightThreads_SplitsTheWorkTheSameWayAsOverOne()
    {
        using var over8 = ManyWorkshops(threads: 8);
        using var over1 = ManyWorkshops(threads: 1);

        over8.Advance(2);
        over1.Advance(2);

        Assert.That(over8.Metric("idle:workshops.chunks"), Is.EqualTo(over1.Metric("idle:workshops.chunks")));
    }

    private static IdleWorld ManyWorkshops(int threads) =>
        new(IdleWorld.Content(IdleWorld.Pack("many")), threads: threads, mostLiveEntityIds: 1_024);
}
