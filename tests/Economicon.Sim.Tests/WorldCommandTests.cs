// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A command is an action arriving from outside the world (design section 4.7): the host submits it between
/// two ticks, and the tick it targets applies it, in the engine's own step, before any module's system of
/// the ApplyCommands phase runs.
/// </summary>
public class WorldCommandTests
{
    private const string CommandStep = "engine:apply-commands";

    // Three hash ticks of the world's two stores: the ledger and the world's own store of its entity IDs.
    private const int ThreeTicksOfTrail = 3 * 2;

    // Three ticks of postings, written down out of apply order. Applied by player slot and then sequence,
    // tick 0 posts 1, 2, 3 to row 0, tick 1 posts 4, 5, 6 to it, and tick 2 posts 9, 8 to row 1.
    private static readonly PostingOrder[] Orders =
    [
        new(Tick: 0, Slot: 1, Sequence: 0, Row: 0, Amount: 3),
        new(Tick: 0, Slot: 0, Sequence: 1, Row: 0, Amount: 2),
        new(Tick: 0, Slot: 0, Sequence: 0, Row: 0, Amount: 1),
        new(Tick: 1, Slot: 2, Sequence: 5, Row: 0, Amount: 6),
        new(Tick: 1, Slot: 0, Sequence: 9, Row: 0, Amount: 4),
        new(Tick: 1, Slot: 1, Sequence: 0, Row: 0, Amount: 5),
        new(Tick: 2, Slot: 0, Sequence: 1, Row: 1, Amount: 8),
        new(Tick: 2, Slot: 0, Sequence: 0, Row: 1, Amount: 9),
    ];

    private static readonly long[] OrdersApplied = [123_456, 98, 0, 0];

    private static readonly string[] TheAbsentTypesCommand = ["a:absent slot 2 tick 0 sequence 5 payload 010203"];

    [Test]
    public void Advance_WithACommandForTheTickTheWorldRunsNext_AppliesItAndTheCommandLeavesTheQueue()
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        world.Advance();

        Commands.Post(world, tick: world.Tick, slot: 0, sequence: 0, row: 2, amount: 7);
        var queuedBefore = world.QueuedCommandCount;
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(postings.Values, Is.EqualTo(new long[] { 0, 0, 7, 0 }));
            Assert.That(queuedBefore, Is.EqualTo(1));
            Assert.That(world.QueuedCommandCount, Is.Zero);
        });
    }

    [Test]
    public void Advance_WithACommandForALaterTick_AppliesItInThatTickAndNotBefore()
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        Commands.Post(world, tick: 2, slot: 0, sequence: 0, row: 0, amount: 7);

        world.Advance();
        world.Advance();
        var valuesBeforeItsTick = postings.Values;
        var queuedBeforeItsTick = world.QueuedCommandCount;
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(valuesBeforeItsTick, Is.All.Zero);
            Assert.That(queuedBeforeItsTick, Is.EqualTo(1));
            Assert.That(postings.Values, Is.EqualTo(new long[] { 7, 0, 0, 0 }));
            Assert.That(world.QueuedCommandCount, Is.Zero);
        });
    }

    // The systems' IDs sort before the step's and neither names it in a constraint, so by ID alone both
    // would run first: the bug this catches is a command step placed like any other system of its phase.
    [Test]
    public void Advance_WithModuleSystemsInApplyCommands_AppliesTheTicksCommandsBeforeAnyOfThemRuns()
    {
        using var host = new WorldHost();
        var seen = new List<long>();
        var postings = new PostingsModule((ledger, _) =>
        [
            Commands.Reader("a:early", ledger, seen),
            Commands.Reader("a:first", ledger, seen),
        ]);
        var world = host.Build([postings]);
        Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 7);

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.EqualTo(new long[] { 7, 7 }));
            Assert.That(world.GetSystem(0), Is.EqualTo(new NamespacedId(CommandStep)));
            Assert.That(world.GetPhase(0), Is.EqualTo(SystemPhase.ApplyCommands));
        });
    }

    // The order is part of every result two machines compare: a peer's commands arrive when the network
    // delivers them, and a tick must not depend on that.
    [Test]
    public void Advance_WithTheSameCommandsSubmittedForwardReversedAndInterleaved_AppliesThemInOneOrder()
    {
        using var forwardHost = new WorldHost();
        using var reversedHost = new WorldHost();
        using var interleavedHost = new WorldHost();
        var forwardPostings = new PostingsModule();
        var reversedPostings = new PostingsModule();
        var interleavedPostings = new PostingsModule();
        var forward = forwardHost.Build([forwardPostings]);
        var reversed = reversedHost.Build([reversedPostings]);
        var interleaved = interleavedHost.Build([interleavedPostings]);

        Commands.PostAll(forward, Orders, 0, 1, 2, 3, 4, 5, 6, 7);
        Commands.PostAll(reversed, Orders, 7, 6, 5, 4, 3, 2, 1, 0);
        Commands.PostAll(interleaved, Orders, 6, 0, 3, 7, 1, 4, 2, 5);
        Trail.AdvanceTicks(forward, ticks: 3);
        Trail.AdvanceTicks(reversed, ticks: 3);
        Trail.AdvanceTicks(interleaved, ticks: 3);

        Assert.Multiple(() =>
        {
            Assert.That(forwardPostings.Values, Is.EqualTo(OrdersApplied));
            Assert.That(reversedPostings.Values, Is.EqualTo(OrdersApplied));
            Assert.That(interleavedPostings.Values, Is.EqualTo(OrdersApplied));
            Assert.That(Trail.EntriesOf(forward), Has.Length.EqualTo(ThreeTicksOfTrail));
            Assert.That(Trail.EntriesOf(reversed), Is.EqualTo(Trail.EntriesOf(forward)));
            Assert.That(Trail.EntriesOf(interleaved), Is.EqualTo(Trail.EntriesOf(forward)));
        });
    }

    [Test]
    public void GetQueuedCommand_AfterATick_ListsTheCommandsOfLaterTicksInApplyOrderWithTheirPayloads()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        Commands.PostAll(world, Orders, 6, 0, 3, 7, 1, 4, 2, 5);

        world.Advance();

        Assert.That(Commands.Queued(world), Is.EqualTo(new[]
        {
            Commands.QueuedPosting(tick: 1, slot: 0, sequence: 9, row: 0, amount: 4),
            Commands.QueuedPosting(tick: 1, slot: 1, sequence: 0, row: 0, amount: 5),
            Commands.QueuedPosting(tick: 1, slot: 2, sequence: 5, row: 0, amount: 6),
            Commands.QueuedPosting(tick: 2, slot: 0, sequence: 0, row: 1, amount: 9),
            Commands.QueuedPosting(tick: 2, slot: 0, sequence: 1, row: 1, amount: 8),
        }));
    }

    [TestCase(-1)]
    [TestCase(8)]
    public void GetQueuedCommand_OutsideTheQueuedCommands_Throws(int index)
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        Commands.PostAll(world, Orders, 0, 1, 2, 3, 4, 5, 6, 7);

        Assert.Throws<ArgumentOutOfRangeException>(() => world.GetQueuedCommand(index));
    }

    // What a snapshot will keep of the queue is this list: handed to a new world, it has to be the whole of
    // what the queue held.
    [Test]
    public void Submit_OfEveryCommandAnotherWorldListsAsQueued_GivesAFreshWorldTheSameTrail()
    {
        using var host = new WorldHost();
        using var freshHost = new WorldHost();
        var postings = new PostingsModule();
        var freshPostings = new PostingsModule();
        var world = host.Build([postings]);
        var fresh = freshHost.Build([freshPostings]);
        Commands.PostAll(world, Orders, 6, 0, 3, 7, 1, 4, 2, 5);

        Resubmit(world, fresh);
        Trail.AdvanceTicks(world, ticks: 3);
        Trail.AdvanceTicks(fresh, ticks: 3);

        Assert.Multiple(() =>
        {
            Assert.That(freshPostings.Values, Is.EqualTo(OrdersApplied));
            Assert.That(Trail.EntriesOf(fresh), Is.EqualTo(Trail.EntriesOf(world)));
            Assert.That(Trail.EntriesOf(fresh), Has.Length.EqualTo(ThreeTicksOfTrail));
        });
    }

    // Room for three postings' bytes. The first leaves with its tick, and the fourth then fits only once the
    // two still queued have been moved up: the bug this catches is a payload read from where it used to be.
    [Test]
    public void Submit_WhenTheQueuedPayloadsHaveToBeMovedToMakeRoom_KeepsEveryPayloadWithItsCommand()
    {
        using var host = new WorldHost(commandPayloadBytes: 3 * Posting.ByteCount);
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 1);
        Commands.Post(world, tick: 1, slot: 0, sequence: 1, row: 1, amount: 3);
        Commands.Post(world, tick: 1, slot: 0, sequence: 0, row: 1, amount: 2);
        world.Advance();

        Commands.Post(world, tick: 2, slot: 0, sequence: 0, row: 2, amount: 4);
        var queued = Commands.Queued(world);
        Trail.AdvanceTicks(world, ticks: 2);

        Assert.Multiple(() =>
        {
            Assert.That(queued, Is.EqualTo(new[]
            {
                Commands.QueuedPosting(tick: 1, slot: 0, sequence: 0, row: 1, amount: 2),
                Commands.QueuedPosting(tick: 1, slot: 0, sequence: 1, row: 1, amount: 3),
                Commands.QueuedPosting(tick: 2, slot: 0, sequence: 0, row: 2, amount: 4),
            }));
            Assert.That(postings.Values, Is.EqualTo(new long[] { 1, 23, 4, 0 }));
        });
    }

    // A peer or an old log may name a command type this world's modules do not have: the command is queued
    // and listed like any other, and its tick takes it off the queue having changed nothing.
    [Test]
    public void Advance_WithACommandOfATypeNoModuleRegistered_ChangesNothingAndTheCommandLeavesTheQueue()
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        world.Submit(new Command(new NamespacedId("a:absent"), playerSlot: 2, targetTick: 0, sequence: 5, [1, 2, 3]));
        var queued = Commands.Queued(world);

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(queued, Is.EqualTo(TheAbsentTypesCommand));
            Assert.That(postings.Values, Is.All.Zero);
            Assert.That(world.QueuedCommandCount, Is.Zero);
        });
    }

    [Test]
    public void Advance_WithACommandItsActionsValidationDoesNotAccept_ChangesNothing()
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 0);
        Commands.Post(world, tick: 0, slot: 0, sequence: 1, row: 0, amount: 7);

        world.Advance();

        Assert.That(postings.Values, Is.EqualTo(new long[] { 7, 0, 0, 0 }));
    }

    [Test]
    public void Advance_WithACommandWhosePayloadItsTypeCannotRead_ChangesNothing()
    {
        using var host = new WorldHost();
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        world.Submit(new Command(new NamespacedId(PostingsModule.Post), playerSlot: 0, targetTick: 0, sequence: 0, [1, 2, 3]));
        Commands.Post(world, tick: 0, slot: 0, sequence: 1, row: 0, amount: 7);

        world.Advance();

        Assert.That(postings.Values, Is.EqualTo(new long[] { 7, 0, 0, 0 }));
    }

    // Straight from one world's read-back into the other's queue: the payload is handed over as the span the
    // first world gave, as a snapshot's reader will.
    private static void Resubmit(World from, World to)
    {
        for (var i = 0; i < from.QueuedCommandCount; i++)
        {
            to.Submit(from.GetQueuedCommand(i));
        }
    }
}