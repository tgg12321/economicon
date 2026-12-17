// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a host gets wrong itself is refused when it submits, with an exception that names the values and
/// with the world left as it was: the queue's read-back and the trail the world goes on to leave are those
/// of a twin world that was never asked. What a command gets wrong is not for here: its tick decides that.
/// </summary>
public class WorldCommandRefusalTests
{
    private const string Meddler = "a:meddler";

    [Test]
    public void Submit_ForATickThatHasAlreadyRun_IsRefusedNamingTheCommandAndTheWorldsNextTick()
    {
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var world = WithOnePostingQueued(host, ticksRun: 2);
        var twin = WithOnePostingQueued(twinHost, ticksRun: 2);

        var refused = Assert.Throws<ArgumentException>(
            () => Commands.Post(world, tick: 1, slot: 3, sequence: 4, row: 0, amount: 9));

        Assert.That(refused!.Message, Does.Contain("'a:post'").And.Contain("player slot 3")
            .And.Contain("sequence 4").And.Contain("targets tick 1").And.Contain("next tick is 2"));
        AssertGoesOnAsItsTwin(world, twin);
    }

    // The tick the world runs next has not run: a command for it is taken. The bug this catches is a check
    // that refuses the current tick along with the past ones.
    [Test]
    public void Submit_ForTheTickTheWorldRunsNext_IsTaken()
    {
        using var host = new WorldHost();
        var world = WithOnePostingQueued(host, ticksRun: 2);

        Commands.Post(world, tick: 2, slot: 3, sequence: 4, row: 0, amount: 9);

        Assert.That(world.QueuedCommandCount, Is.EqualTo(2));
    }

    [Test]
    public void Submit_WithTheTargetTickPlayerSlotAndSequenceOfAQueuedCommand_IsRefusedNamingThem()
    {
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var world = WithOnePostingQueued(host);
        var twin = WithOnePostingQueued(twinHost);

        var refused = Assert.Throws<ArgumentException>(
            () => Commands.Post(world, tick: 1, slot: 0, sequence: 0, row: 3, amount: 9));

        Assert.That(refused!.Message, Does.Contain("'a:post'").And.Contain("player slot 0")
            .And.Contain("sequence 0").And.Contain("tick 1").And.Contain("already queued"));
        AssertGoesOnAsItsTwin(world, twin);
    }

    // One key apart in each of the three, so each is a command of its own: the bug this catches is a
    // duplicate check that compares fewer than all three.
    [TestCase(2, 0, 0)]
    [TestCase(1, 1, 0)]
    [TestCase(1, 0, 1)]
    public void Submit_WithOneOfTheThreeKeysDifferentFromAQueuedCommands_IsTaken(long tick, int slot, long sequence)
    {
        using var host = new WorldHost();
        var world = WithOnePostingQueued(host);

        Commands.Post(world, tick, slot, sequence, row: 3, amount: 9);

        Assert.That(world.QueuedCommandCount, Is.EqualTo(2));
    }

    [Test]
    public void Submit_WhenTheQueueHoldsItsCapacityOfCommands_IsRefusedNamingTheCommandAndTheCapacity()
    {
        using var host = new WorldHost(commands: 1);
        using var twinHost = new WorldHost(commands: 1);
        var world = WithOnePostingQueued(host);
        var twin = WithOnePostingQueued(twinHost);

        var refused = Assert.Throws<InvalidOperationException>(
            () => Commands.Post(world, tick: 1, slot: 3, sequence: 4, row: 0, amount: 9));

        Assert.That(refused!.Message, Does.Contain("'a:post'").And.Contain("player slot 3")
            .And.Contain("sequence 4").And.Contain("tick 1").And.Contain("full").And.Contain("1 commands"));
        AssertGoesOnAsItsTwin(world, twin);
    }

    // Room for one posting and one byte short of a second: the second posting is the one that does not fit.
    [Test]
    public void Submit_WhenThePayloadDoesNotFitTheQueuesBytes_IsRefusedNamingTheCommandAndTheBytes()
    {
        const int capacity = (2 * Posting.ByteCount) - 1;
        using var host = new WorldHost(commandPayloadBytes: capacity);
        using var twinHost = new WorldHost(commandPayloadBytes: capacity);
        var world = WithOnePostingQueued(host);
        var twin = WithOnePostingQueued(twinHost);

        var refused = Assert.Throws<InvalidOperationException>(
            () => Commands.Post(world, tick: 1, slot: 3, sequence: 4, row: 0, amount: 9));

        Assert.That(refused!.Message, Does.Contain("'a:post'").And.Contain("player slot 3")
            .And.Contain("sequence 4").And.Contain("tick 1")
            .And.Contain($"payload of {Posting.ByteCount} bytes")
            .And.Contain($"{Posting.ByteCount} of the {capacity} payload bytes"));
        AssertGoesOnAsItsTwin(world, twin);
    }

    [Test]
    public void Submit_WithAPayloadOverTheLimitOfOneCommand_IsRefusedNamingTheCommandAndTheLimit()
    {
        using var host = new WorldHost(commandPayloadByteLimit: Posting.ByteCount);
        using var twinHost = new WorldHost(commandPayloadByteLimit: Posting.ByteCount);
        var world = WithOnePostingQueued(host);
        var twin = WithOnePostingQueued(twinHost);

        var refused = Assert.Throws<ArgumentException>(() => world.Submit(new Command(
            new NamespacedId(PostingsModule.Post),
            playerSlot: 3,
            targetTick: 1,
            sequence: 4,
            new byte[Posting.ByteCount + 1])));

        Assert.That(refused!.Message, Does.Contain("'a:post'").And.Contain("player slot 3")
            .And.Contain("sequence 4").And.Contain("tick 1")
            .And.Contain($"payload of {Posting.ByteCount + 1} bytes")
            .And.Contain($"limit of {Posting.ByteCount} bytes"));
        AssertGoesOnAsItsTwin(world, twin);
    }

    /// <summary>
    /// A typed submit writes the payload through the byte format into the room one command of the world may
    /// take, so an input that does not fit is refused by the format, naming the limit, before anything is
    /// queued.
    /// </summary>
    [Test]
    public void Submit_WithATypedPayloadOverTheLimitOfOneCommand_IsRefusedNamingTheLimit()
    {
        using var host = new WorldHost(commandPayloadByteLimit: Posting.ByteCount - 1);
        var world = host.Build([new PostingsModule()]);

        var refused = Assert.Throws<ByteFormatException>(
            () => Commands.Post(world, tick: 1, slot: 3, sequence: 4, row: 0, amount: 9));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain($"the limit is {Posting.ByteCount - 1}"));
            Assert.That(world.QueuedCommandCount, Is.Zero);
        });
    }

    // A system changes the world by calling an action, which a replay regenerates; a command it submitted
    // would be an input nobody recorded.
    [Test]
    public void Submit_FromASystemWhileATickRuns_IsRefusedNamingTheSystem()
    {
        using var host = new WorldHost();
        World? world = null;
        var postings = new PostingsModule((_, _) =>
        [
            new SystemDeclaration(
                new NamespacedId(Meddler),
                SystemPhase.Update,
                new ActingSystem(tick => Commands.Post(world!, tick + 1, slot: 3, sequence: 4, row: 0, amount: 9))),
        ]);
        world = host.Build([postings]);
        Commands.Post(world, tick: 1, slot: 0, sequence: 0, row: 0, amount: 5);
        var queued = Commands.Queued(world);

        var refused = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("'a:meddler'").And.Contain("'a:post'")
                .And.Contain("while tick 0 runs"));
            Assert.That(Commands.Queued(world), Is.EqualTo(queued));
            Assert.That(postings.Values, Is.All.Zero);
        });
    }

    // A tick that failed inside a system faults the world, which refuses a command until it is restored
    // (work/m2-faulted-world); after the restore the host is nobody's system again and may submit.
    [Test]
    public void Submit_AfterARestoreFollowingASystemThatThrew_IsTaken()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule((_, _) =>
        [
            new SystemDeclaration(
                new NamespacedId(Meddler),
                SystemPhase.Update,
                new ActingSystem(_ => throw new InvalidOperationException("The system failed."))),
        ])]);
        var saved = SavedWorldState.SnapshotOf(world);
        Assert.Throws<InvalidOperationException>(world.Advance);
        world.Restore(saved);

        Commands.Post(world, tick: 1, slot: 0, sequence: 0, row: 0, amount: 5);

        Assert.That(world.QueuedCommandCount, Is.EqualTo(1));
    }

    [TestCase(-1, 1024, 64, "-1 commands")]
    [TestCase(64, -1, 64, "-1 payload bytes")]
    [TestCase(64, 1024, -1, "-1 bytes")]
    public void Build_WithANegativeCommandCapacityOrLimit_IsALoadErrorNamingTheNumber(
        int commands, int payloadBytes, int payloadByteLimit, string named)
    {
        using var host = new WorldHost(
            commands: commands, commandPayloadBytes: payloadBytes, commandPayloadByteLimit: payloadByteLimit);

        var thrown = Assert.Throws<WorldLoadException>(() => host.Build([new PostingsModule()]));

        Assert.That(thrown!.Message, Does.Contain(named));
    }

    // A world that has run some ticks and holds one posting for the tick after the one it runs next.
    private static World WithOnePostingQueued(WorldHost host, int ticksRun = 0)
    {
        var world = host.Build([new PostingsModule()]);
        Trail.AdvanceTicks(world, ticksRun);
        Commands.Post(world, tick: ticksRun + 1, slot: 0, sequence: 0, row: 0, amount: 5);
        return world;
    }

    private static void AssertGoesOnAsItsTwin(World world, World twin)
    {
        Assert.That(Commands.Queued(world), Is.EqualTo(Commands.Queued(twin)).And.Length.EqualTo(1));

        Trail.AdvanceTicks(world, ticks: 2);
        Trail.AdvanceTicks(twin, ticks: 2);
        Assert.That(Trail.EntriesOf(world), Is.EqualTo(Trail.EntriesOf(twin)));
    }
}
