// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A tick that threw leaves nothing of itself behind the tick boundary: the events it published are dropped
/// rather than carried into the next tick or handed to the host, the commands it already applied leave the
/// queue, and what its systems only recorded is dropped. A failed tick also faults the world
/// (<see cref="World.Fault"/>), so the way on is a restore: a world put back where the failed tick began runs
/// that tick again from a world whose per-tick state is empty, and a tick that stays inside its world's
/// capacities passes however the tick before it failed (design section 4.7).
/// </summary>
public class WorldFailedTickTests
{
    private const string Publisher = "a:publish";
    private const string Reader = "a:read";

    // Rows of the acting module's ledger the failing postings go to, and what each posts.
    private const int Row = 0;
    private const long Amount = 1;

    // An action that never reaches the apply it would fail on: the reference world's, which applies every
    // command of its tick.
    private const int NoApplyFails = 0;

    /// <summary>
    /// The bug this catches: a tick that threw leaving its events in their buffers, which makes the world's
    /// own empty-queue check false at the boundary and a snapshot of the world hold the failed tick's events.
    /// </summary>
    [Test]
    public void Advance_OfATickThatPublishedPastTheEventCapacity_LeavesTheEventQueueEmpty()
    {
        const int Capacity = 3;
        using var host = new WorldHost(eventCapacity: Capacity);
        var world = host.Build([PublishingThenReading([Capacity + 1], [])]);

        Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(world.EventQueueIsEmpty, Is.True);
    }

    /// <summary>
    /// The bug this catches: the failed tick's events still in the buffers fail every later tick on the same
    /// capacity, naming a limit the tick it blames stayed well inside.
    /// </summary>
    [Test]
    public void Advance_AfterARestoreFollowingATickThatFailedOnTheEventCapacity_RunsTheTickAndReadsItsEvents()
    {
        const int Capacity = 4;
        const int Inside = 3;
        var read = new List<int>();
        using var host = new WorldHost(eventCapacity: Capacity);
        var world = host.Build([PublishingThenReading([Inside, Capacity + 1, Inside], read)]);
        world.Advance();
        var beforeTheFailure = SavedWorldState.SnapshotOf(world);

        Assert.Throws<InvalidOperationException>(world.Advance);
        world.Restore(beforeTheFailure);
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.EqualTo(new[] { Inside, Inside }));
            Assert.That(world.Tick, Is.EqualTo(2));
            Assert.That(world.EventQueueIsEmpty, Is.True);
        });
    }

    /// <summary>
    /// What the host reads after a failed tick is the last tick that ran to its end: a failed tick's events
    /// are of a tick that did not happen, and presentation never sees them.
    /// </summary>
    [Test]
    public void OutboundLastTick_AfterATickThatFailedOnTheEventCapacity_HoldsTheLastWholeTicksEvents()
    {
        const int Capacity = 4;
        const int Whole = 2;
        var signals = PublishingThenReading([Whole, Capacity + 1], [], outbound: true);
        using var host = new WorldHost(eventCapacity: Capacity);
        var world = host.Build([signals]);
        world.Advance();

        Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(signals.Made!.OutboundLastTick.Length, Is.EqualTo(Whole));
    }

    /// <summary>
    /// The bug this catches: a tick whose apply step threw keeping the commands it had already applied in the
    /// queue, so the next tick applies them a second time and the world holds state no command asked for.
    /// </summary>
    [Test]
    public void Advance_AfterATickWhoseActionThrew_AppliesEachOfTheTicksCommandsOnce()
    {
        using var host = new WorldHost();
        using var referenceHost = new WorldHost();
        var world = PostingThreeCommands(host, failsOnApply: 2);
        var reference = PostingThreeCommands(referenceHost, NoApplyFails);
        reference.Advance();
        var beforeTheFailure = SavedWorldState.SnapshotOf(world);

        Assert.Throws<InvalidOperationException>(world.Advance);
        world.Restore(beforeTheFailure);
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(LedgerRow(world), Is.EqualTo(LedgerRow(reference)));
            Assert.That(world.QueuedCommandCount, Is.EqualTo(reference.QueuedCommandCount));
        });
    }

    /// <summary>
    /// A failed tick and the tick that runs it again leave the same state on every machine and in every run:
    /// what the queue dropped and what the next tick applied are the same both times.
    /// </summary>
    [Test]
    public void HashTrail_OfTwoWorldsWhoseTickFailedTheSameWay_IsTheSame()
    {
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var world = PostingThreeCommands(host, failsOnApply: 2);
        var twin = PostingThreeCommands(twinHost, failsOnApply: 2);
        var beforeTheFailure = SavedWorldState.SnapshotOf(world);
        var twinsBeforeTheFailure = SavedWorldState.SnapshotOf(twin);

        Assert.Throws<InvalidOperationException>(world.Advance);
        Assert.Throws<InvalidOperationException>(twin.Advance);
        world.Restore(beforeTheFailure);
        twin.Restore(twinsBeforeTheFailure);
        world.Advance();
        twin.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(Trail.Fold(Trail.EntriesOf(world)), Is.EqualTo(Trail.Fold(Trail.EntriesOf(twin))));
            Assert.That(world.FinalStateHash(), Is.EqualTo(twin.FinalStateHash()));
        });
    }

    /// <summary>
    /// The bug this catches: a failed tick's recorded spawns staying in the buffer, so the tick that runs
    /// again records them a second time and the world spawns twice what one tick asked for.
    /// </summary>
    [Test]
    public void Advance_AfterATickThatFailedWithASpawnRecorded_SpawnsItOnce()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var ticksRun = 0;
        var world = host.Build([herd, new SystemsModule("b:churner",
        [
            Herding.Declared(
                "b:spawner", SystemPhase.Update, (in SystemContext context) => context.Spawn(herd.Trees)),
            new SystemDeclaration(
                new NamespacedId("b:failer"),
                SystemPhase.Update,
                new ContextSystem((in SystemContext _) =>
                {
                    if (ticksRun++ == 0)
                    {
                        throw new InvalidOperationException(FailingPostingAction.Failure);
                    }
                }))
            {
                // After the spawn, so the tick throws with a spawn recorded and not yet applied.
                After = [new NamespacedId("b:spawner")],
            },
        ])]);

        var beforeTheFailure = SavedWorldState.SnapshotOf(world);

        Assert.Throws<InvalidOperationException>(world.Advance);
        var liveAfterTheFailedTick = world.Entities.LiveCount;
        world.Restore(beforeTheFailure);
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(liveAfterTheFailedTick, Is.Zero);
            Assert.That(world.Entities.LiveCount, Is.EqualTo(1));
        });
    }

    // A module whose Update system publishes as many events as the next number of counts says, and whose
    // Publish system notes how many of them it read: one world then publishes a chosen number each tick.
    private static SignalsModule PublishingThenReading(int[] counts, List<int> read, bool outbound = false)
    {
        var publishes = 0;
        return new SignalsModule(
            "a:signals",
            posted =>
            [
                new SystemDeclaration(
                    new NamespacedId(Publisher),
                    SystemPhase.Update,
                    new ContextSystem((in SystemContext context) =>
                    {
                        var count = counts[publishes++];
                        for (var each = 0; each < count; each++)
                        {
                            posted.Publish(in context, new Signal(each, each));
                        }
                    })),
                new SystemDeclaration(
                    new NamespacedId(Reader),
                    SystemPhase.Publish,
                    new ContextSystem((in SystemContext _) => read.Add(posted.PublishedThisTick.Length))),
            ],
            outbound: outbound);
    }

    // A world with three commands of one amount each queued for its first tick, whose action throws instead
    // of posting on the apply given: the tick fails partway through its own commands.
    private static World PostingThreeCommands(WorldHost host, int failsOnApply)
    {
        var world = host.Build([new ActingModule((ledger, _) => new FailingPostingAction(ledger, failsOnApply))]);
        Act(world, sequence: 0);
        Act(world, sequence: 1);
        Act(world, sequence: 2);
        return world;
    }

    private static void Act(World world, long sequence) =>
        world.Submit(
            new NamespacedId(ActingModule.Act),
            playerSlot: 0,
            targetTick: 0,
            sequence,
            new Posting(Row, Amount),
            Posting.Write);

    private static long LedgerRow(World world) =>
        ((TableStore)world.GetStore(new NamespacedId(ActingModule.Ledger)))
            .Read<long>(ActingModule.Column)[Row];
}
