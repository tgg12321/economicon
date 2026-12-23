// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// Putting the game down and picking it up again: a save written in the middle of a played run, read back
/// into a world built the same way, plays on to the state the run that never stopped reached. The run is
/// played by a bot up to the save so the save carries a game with workshops, stock and coins in it, and
/// plays on without orders afterwards, so what the two runs do after the save is the same.
/// </summary>
[TestFixture]
internal sealed class IdleSaveContinuationTests
{
    private const int TicksBeforeTheSave = 48;
    private const int TicksAfterIt = 40;

    [Test]
    public void SaveTakenMidRun_LoadedAndPlayedOn_ReachesTheHashOfARunThatNeverStopped()
    {
        using var straight = APlayedGame();
        straight.Advance(TicksAfterIt);

        using var loaded = AGameContinuedFromASaveTakenMidRun();
        loaded.Advance(TicksAfterIt);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.World.Tick, Is.EqualTo(straight.World.Tick));
            Assert.That(loaded.World.FinalStateHash(), Is.EqualTo(straight.World.FinalStateHash()));
        });
    }

    [Test]
    public void SaveTakenMidRun_LoadedAndCaughtUpInSlices_ReachesTheHashOfARunThatNeverStopped()
    {
        using var straight = APlayedGame();
        straight.Advance(TicksAfterIt);

        using var loaded = AGameContinuedFromASaveTakenMidRun();
        var catchUp = new CatchUp(loaded.World, ticksMissed: TicksAfterIt, ticksPerSlice: 9);
        while (catchUp.RunOneSlice())
        {
            // Every slice of the time the game was away.
        }

        Assert.Multiple(() =>
        {
            Assert.That(catchUp.Progress, Is.EqualTo(new CatchUpProgress(TicksAfterIt, TicksAfterIt, 5)));
            Assert.That(loaded.World.FinalStateHash(), Is.EqualTo(straight.World.FinalStateHash()));
        });
    }

    [Test]
    public void SaveTakenMidRun_Loaded_StandsWhereTheRunStoodWhenItWasTaken()
    {
        using var straight = APlayedGame();
        using var loaded = AGameContinuedFromASaveTakenMidRun();

        Assert.Multiple(() =>
        {
            Assert.That(loaded.World.Tick, Is.EqualTo(TicksBeforeTheSave));
            Assert.That(loaded.World.FinalStateHash(), Is.EqualTo(straight.World.FinalStateHash()));

            // The save is of a game that has got somewhere, not of one still at its opening state: a load
            // that restored nothing would pass the hash test on an empty world.
            Assert.That(straight.Metric("idle:workshops.standing"), Is.GreaterThan(0));
            Assert.That(loaded.Coins, Is.EqualTo(straight.Coins).And.Not.Zero);
        });
    }

    // A game a greedy bot has played to the tick the save is taken at, and no further: what the run that
    // never stopped and the run that was saved both stand on.
    private static IdleWorld APlayedGame()
    {
        var content = IdleWorld.Content();
        var game = new IdleWorld(content);
        var bot = new GreedyBot(game.World, content.Defs);
        game.Advance(TicksBeforeTheSave, bot.Play);
        return game;
    }

    // That same game, written out as a save and read back into a world built the same way: what a player's
    // own machine does when the game is started again.
    private static IdleWorld AGameContinuedFromASaveTakenMidRun()
    {
        byte[] bytes;
        using (var played = APlayedGame())
        {
            using var written = new MemoryStream();
            SaveWriter.Write(
                written,
                new SaveContents
                {
                    Snapshot = WorldSnapshot.Of(played.World),
                    Modules = SavedModule.AllOf(played.World),
                    Stores = SavedStoreVersion.AllOf(played.World),
                });
            bytes = written.ToArray();
        }

        var loaded = new IdleWorld(IdleWorld.Content());
        using var read = new MemoryStream(bytes);
        var load = new SaveLoad(read, loaded.World, new SaveReadLimits());
        Assert.That(load.ReadTheSave(), Is.Null, "the save names content this build does not have");
        load.RestoreTheWorld();
        return loaded;
    }
}
