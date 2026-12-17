// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a world takes back from a saved world's state, and what it refuses: the commands its queue cannot
/// take, a queue that is not in apply order, and a saved state of another world
/// (work/m2-snapshots/progress.md, T5). The restore of a real snapshot is in Economicon.Persistence.Tests.
/// </summary>
public class WorldRestoreTests
{
    private const int QueueCapacity = 4;

    [Test]
    public void Restore_OfAStateWithTheCommandsAWorldHadQueued_QueuesThemInApplyOrder()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        world.Advance();
        var saved = SavedWorldState.Of(world)
            .WithCommand(PostingsModule.Post, slot: 0, tick: 3, sequence: 1)
            .WithCommand(PostingsModule.Post, slot: 2, tick: 5, sequence: 1);

        world.Restore(saved);

        Assert.Multiple(() =>
        {
            Assert.That(world.QueuedCommandCount, Is.EqualTo(2));
            Assert.That(world.GetQueuedCommand(0).TargetTick, Is.EqualTo(3));
            Assert.That(world.GetQueuedCommand(1).PlayerSlot, Is.EqualTo(2));
        });
    }

    // The commands a world had queued before the restore are of a run it is leaving: a loaded world waits
    // for exactly the saved world's commands, so a command of the world it was is not applied twice.
    [Test]
    public void Restore_OfAStateWithNothingQueued_DropsTheCommandsTheWorldHadQueued()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        world.Advance();
        var saved = SavedWorldState.Of(world);
        Commands.Post(world, tick: 4, slot: 0, sequence: 1, row: 0, amount: 5);

        world.Restore(saved);

        Assert.That(world.QueuedCommandCount, Is.Zero);
    }

    [Test]
    public void Restore_OfAStateWithMoreCommandsThanTheWorldsQueueHolds_IsRefusedNamingBothCounts()
    {
        using var host = new WorldHost(commands: QueueCapacity);
        var world = host.Build([new PostingsModule()]);
        var saved = SavedWorldState.Of(world);
        for (var sequence = 0; sequence <= QueueCapacity; sequence++)
        {
            saved.WithCommand(PostingsModule.Post, slot: 0, tick: 2, sequence);
        }

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(saved));

        Assert.That(failure.Message, Does.Contain("5 commands queued").And.Contain("holds 4"));
    }

    [Test]
    public void Restore_OfAStateWhoseCommandsCarryMorePayloadBytesThanTheQueueHolds_IsRefusedNamingBothCounts()
    {
        using var host = new WorldHost(commandPayloadBytes: 16, commandPayloadByteLimit: 16);
        var world = host.Build([new PostingsModule()]);
        var saved = SavedWorldState.Of(world)
            .WithCommand(PostingsModule.Post, slot: 0, tick: 2, sequence: 1, payloadBytes: 16)
            .WithCommand(PostingsModule.Post, slot: 0, tick: 2, sequence: 2, payloadBytes: 16);

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(saved));

        Assert.That(failure.Message, Does.Contain("32 payload bytes").And.Contain("holds 16"));
    }

    [Test]
    public void Restore_OfAStateWithACommandOverThePayloadLimit_IsRefusedNamingTheLimit()
    {
        using var host = new WorldHost(commandPayloadByteLimit: 8);
        var world = host.Build([new PostingsModule()]);
        var saved = SavedWorldState.Of(world)
            .WithCommand(PostingsModule.Post, slot: 0, tick: 2, sequence: 1, payloadBytes: 9);

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(saved));

        Assert.That(failure.Message, Does.Contain("9 payload bytes").And.Contain("the 8 a command"));
    }

    // A queue in any other order than apply order is no world's own, and it is what a duplicate command
    // looks like: two commands of one player slot with one sequence for one tick land next to each other.
    [TestCase(1, 1, Description = "the same command twice")]
    [TestCase(2, 0, Description = "an earlier tick after a later one")]
    public void Restore_OfAStateWhoseCommandsAreNotInApplyOrder_IsRefusedNamingTheCommand(long tick, long sequence)
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        var saved = SavedWorldState.Of(world)
            .WithCommand(PostingsModule.Post, slot: 0, tick: 2, sequence: 1)
            .WithCommand(PostingsModule.Post, slot: 0, tick, sequence);

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(saved));

        Assert.That(failure.Message, Does.Contain("apply order").And.Contain("does not come after"));
    }

    [Test]
    public void Restore_OfAStateWithACommandForATickTheSavedWorldHadRun_IsRefusedNamingBothTicks()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        var saved = SavedWorldState.Of(world)
            .At(tick: 10)
            .WithCommand(PostingsModule.Post, slot: 0, tick: 9, sequence: 1);

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(saved));

        Assert.That(failure.Message, Does.Contain("targets tick 9").And.Contain("next tick was 10"));
    }

    [Test]
    public void Restore_OfAStateOfAWorldUnderAnotherSeed_IsRefusedNamingBothSeeds()
    {
        using var host = new WorldHost(seed: 11);
        var world = host.Build([new PostingsModule()]);
        var saved = SavedWorldState.Of(world).WithSeed(12);

        var failure = Assert.Throws<ByteFormatException>(() => world.Restore(saved));

        Assert.That(failure.Message, Does.Contain("11").And.Contain("12"));
    }

    [Test]
    public void Restore_OfANullState_Throws()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);

        Assert.Throws<ArgumentNullException>(() => world.Restore(null!));
    }

    // A failed second check replaces the first load attempt too: applying an older checked save after a
    // refusal would silently load a world the caller no longer asked for.
    [Test]
    public void CheckARestoreFrom_AFailedCheckAfterASuccessfulCheck_LeavesNothingToRestore()
    {
        using var host = new WorldHost(seed: 11);
        var world = host.Build([new PostingsModule()]);
        var saved = SavedWorldState.Of(world).At(tick: 10);
        var refused = SavedWorldState.Of(world).WithSeed(12);
        world.CheckARestoreFrom(saved, []);

        Assert.Throws<ByteFormatException>(() => world.CheckARestoreFrom(refused, []));

        Assert.Throws<InvalidOperationException>(() => world.RestoreWhatWasChecked());
        Assert.That(world.Tick, Is.Zero);
    }

    // Even a check refused at its first argument must discard the preceding attempt.
    [Test]
    public void CheckARestoreFrom_ANullCheckAfterASuccessfulCheck_LeavesNothingToRestore()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        world.CheckARestoreFrom(SavedWorldState.Of(world).At(tick: 10), []);

        Assert.Throws<ArgumentNullException>(() => world.CheckARestoreFrom(null!, []));

        Assert.Throws<InvalidOperationException>(() => world.RestoreWhatWasChecked());
        Assert.That(world.Tick, Is.Zero);
    }

    // The ring of per-system times is of the ticks this world ran: a loaded world stands at a tick it never
    // ran, and reporting times for those ticks would be reporting zeros as if they were measurements.
    [Test]
    public void TimedTickCount_OfAWorldRestoredToATickItNeverRan_IsNoneUntilItRunsATick()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        for (var tick = 0; tick < 3; tick++)
        {
            world.Advance();
        }

        var saved = SavedWorldState.Of(world).At(tick: 300);
        world.Restore(saved);
        var afterTheRestore = world.TimedTickCount;
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(afterTheRestore, Is.Zero, "right after the restore");
            Assert.That(world.TimedTickCount, Is.EqualTo(1), "after one tick of its own");
            Assert.That(world.Tick, Is.EqualTo(301), "the tick it carries on from");
        });
    }
}
