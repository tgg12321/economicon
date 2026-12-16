// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a faulted world refuses besides the next tick: a command submitted to it, either overload, because
/// the restore that is the only way on replaces the queue and would drop that command without a word.
/// </summary>
public class WorldFaultedSubmitTests
{
    // The tick the system throws on, with one tick finished before it so the fault is of a world that ran.
    private const long FailingTick = 1;

    // The tick the posting queued before the failure applies on, which the failed tick never reached.
    private const long PostedFor = FailingTick + 1;

    private const string Breaks = "a:breaks";
    private const string Thrown = "This system cannot do its work.";

    /// <summary>
    /// The bug this catches: a faulted world taking a command, which the restore a host has to do next
    /// replaces the queue of, so the command is gone and nothing ever said so.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void Submit_OfAFaultedWorld_IsRefusedWithTheFaultAndChangesNothing(bool typed)
    {
        using var host = new WorldHost();
        var world = FaultedWithOnePostingQueued(host);
        var fault = world.Fault;
        var before = TheStateOf(world);

        var refused = Assert.Throws<WorldFaultedException>(() => Submit(world, typed));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.RefusedCall, Is.EqualTo(nameof(World.Submit)));
            Assert.That(refused.Fault, Is.SameAs(fault));
            Assert.That(refused.Message, Does.Contain($"'{Breaks}'").And.Contain(Thrown));

            // The first fault stays the world's: a refusal of its own does not become how it broke.
            Assert.That(world.Fault, Is.SameAs(fault));
            Assert.That(TheStateOf(world), Is.EqualTo(before));
        });
    }

    /// <summary>
    /// The bug this catches: the typed submit writing its payload, or throwing the byte format's own
    /// refusal, before it looks at the fault, so what a host is told depends on the input it handed in.
    /// </summary>
    [Test]
    public void Submit_OfAFaultedWorldWithAPayloadOverTheLimit_IsRefusedWithTheFaultAndNotTheLimit()
    {
        using var host = new WorldHost(commandPayloadByteLimit: Posting.ByteCount - 1);
        var world = FaultedWithNothingQueued(host);

        var refused = Assert.Throws<WorldFaultedException>(() => Submit(world, typed: true));

        Assert.That(refused!.RefusedCall, Is.EqualTo(nameof(World.Submit)));
    }

    /// <summary>
    /// The bug this catches: a restore clearing the fault but leaving whatever made the world refuse, so a
    /// host that has done the one thing that gets a world back still cannot queue a command on it.
    /// </summary>
    [Test]
    public void Submit_AfterARestoreOfAFaultedWorld_IsTaken()
    {
        using var host = new WorldHost();
        var world = host.Build([Postings()]);
        var saved = SavedWorldState.SnapshotOf(world);
        Trail.AdvanceTicks(world, ticks: (int)FailingTick);
        Assert.Throws<InvalidOperationException>(world.Advance);

        world.Restore(saved);
        Commands.Post(world, PostedFor, slot: 0, sequence: 0, row: 0, amount: 5);

        Assert.That(world.QueuedCommandCount, Is.EqualTo(1));
    }

    // A world whose tick failed in a system that had already written its ledger, holding one posting for a
    // tick that failed tick never reached: the state a host has in hand when a tick throws.
    private static World FaultedWithOnePostingQueued(WorldHost host)
    {
        var world = host.Build([Postings()]);
        Commands.Post(world, PostedFor, slot: 0, sequence: 0, row: 0, amount: 5);
        Trail.AdvanceTicks(world, ticks: (int)FailingTick);
        Assert.Throws<InvalidOperationException>(world.Advance);
        return world;
    }

    private static World FaultedWithNothingQueued(WorldHost host)
    {
        var world = host.Build([Postings()]);
        Trail.AdvanceTicks(world, ticks: (int)FailingTick);
        Assert.Throws<InvalidOperationException>(world.Advance);
        return world;
    }

    // One system that writes the ledger every tick and throws on the failing one, so the stores the refusal
    // must leave alone hold half of a tick that did not happen.
    private static PostingsModule Postings() => new((ledger, _) =>
    [
        new SystemDeclaration(
            new NamespacedId(Breaks),
            SystemPhase.Update,
            new ContextSystem((in SystemContext context) =>
            {
                ledger.Write<long>(PostingsModule.Column)[0] = context.Tick + 1;
                if (context.Tick == FailingTick)
                {
                    throw new InvalidOperationException(Thrown);
                }
            }))
        {
            Writes = [new NamespacedId(PostingsModule.Ledger)],
        },
    ]);

    // Everything the refusal must leave as it was: the tick, the stores as they stand and as the trail
    // holds them, the queue with its payloads, and what earlier ticks rejected.
    private static string TheStateOf(World world) => string.Create(
        CultureInfo.InvariantCulture,
        $"tick {world.Tick} stores {world.StateHashNow():X16} final {world.FinalStateHash():X16} "
        + $"trail [{string.Join(" | ", Trail.EntriesOf(world))}] "
        + $"queued [{string.Join(" | ", Commands.Queued(world))}] rejected {world.RejectedCommandCount}");

    private static void Submit(World world, bool typed)
    {
        if (typed)
        {
            Commands.Post(world, PostedFor, slot: 1, sequence: 0, row: 1, amount: 7);
            return;
        }

        world.Submit(new Command(
            new NamespacedId(PostingsModule.Post),
            playerSlot: 1,
            targetTick: PostedFor,
            sequence: 0,
            Commands.PayloadOf(new Posting(1, 7), Posting.Write)));
    }
}
