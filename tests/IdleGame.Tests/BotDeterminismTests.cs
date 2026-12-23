// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// A bot's run is a run like any other: it ends on the same state wherever its systems were split, and
/// playing its commands back into a fresh world of the same seed arrives at that state again.
/// </summary>
[TestFixture]
internal sealed class BotDeterminismTests
{
    private const int Ticks = 2_000;
    private const int LiveEntityIds = 1_024;

    [Test]
    public void GreedyBot_PlayingOverEightThreads_EndsOnTheHashOfOne()
    {
        Assert.That(HashOfGreedy(threads: 8), Is.EqualTo(HashOfGreedy(threads: 1)));
    }

    [Test]
    public void RandomBot_PlayingOverEightThreads_EndsOnTheHashOfOne()
    {
        Assert.That(HashOfRandom(threads: 8), Is.EqualTo(HashOfRandom(threads: 1)));
    }

    [Test]
    public void GreedyBot_ReplayedFromItsCommandLog_EndsOnTheHashOfThePlay()
    {
        var log = new CommandLog();
        var played = HashOfGreedy(threads: 1, log);

        Assert.Multiple(() =>
        {
            Assert.That(log.Count, Is.GreaterThan(0));
            Assert.That(HashOfReplay(log), Is.EqualTo(played));
        });
    }

    [Test]
    public void RandomBot_ReplayedFromItsCommandLog_EndsOnTheHashOfThePlay()
    {
        var log = new CommandLog();
        var played = HashOfRandom(threads: 1, log);

        Assert.Multiple(() =>
        {
            Assert.That(log.Count, Is.GreaterThan(0));
            Assert.That(HashOfReplay(log), Is.EqualTo(played));
        });
    }

    private static ulong HashOfGreedy(int threads, CommandLog? log = null)
    {
        using var game = NewGame(threads);
        var bot = new GreedyBot(game.World, game.Defs);
        game.Advance(Ticks, () =>
        {
            bot.Play();
            log?.TakeIn(game.World);
        });
        return game.World.FinalStateHash();
    }

    private static ulong HashOfRandom(int threads, CommandLog? log = null)
    {
        using var game = NewGame(threads);
        var bot = new RandomBot(game.World, game.Defs);
        game.Advance(Ticks, () =>
        {
            bot.Play();
            log?.TakeIn(game.World);
        });
        return game.World.FinalStateHash();
    }

    private static ulong HashOfReplay(CommandLog log)
    {
        using var game = NewGame(threads: 1);
        log.PlayInto(game.World, Ticks);
        return game.World.FinalStateHash();
    }

    private static IdleWorld NewGame(int threads) =>
        new(IdleWorld.Content(), threads: threads, mostLiveEntityIds: LiveEntityIds);
}
