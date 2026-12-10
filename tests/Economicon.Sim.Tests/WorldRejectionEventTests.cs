// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A rejected command leaves a sim event of the engine's own type beside the line it writes in the log
/// (design section 4.7): a pack reads it by its ID alone in the tick the command targeted and knows which
/// command was refused and why. A system that calls an action itself is handed its verdict back instead, and
/// leaves no event.
/// </summary>
public class WorldRejectionEventTests
{
    private const string AbsentType = "a:absent";

    private static readonly byte[] NotAPosting = [1, 2, 3];

    /// <summary>
    /// Every field of design section 4.7's rejection, read in the tick the command targeted: the bug this
    /// catches is a rejection published in the tick it was submitted in, or one a pack cannot tell from
    /// another command's.
    /// </summary>
    [Test]
    public void Advance_WithARejectedCommand_PublishesItToASystemOfUpdateInTheTickItTargeted()
    {
        using var host = new WorldHost();
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        var world = host.Build([new PostingsModule(), new RejectionsModule(seen)]);
        Commands.Post(world, tick: 1, slot: 3, sequence: 4, row: 0, amount: 0);

        Trail.AdvanceTicks(world, ticks: 3);

        Assert.That(seen, Is.EqualTo(new[]
        {
            (1L, Rejection(PostingsModule.Post, slot: 3, targetTick: 1, sequence: 4, PostingAction.AmountNotPositive)),
        }));
    }

    // A command of a type no module registered is the engine's own rejection: the event carries the engine's
    // reason, so a pack learns of it the same way it learns of an action's refusal.
    [Test]
    public void Advance_WithACommandOfATypeNoModuleRegistered_PublishesTheEnginesOwnReason()
    {
        using var host = new WorldHost();
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        var world = host.Build([new PostingsModule(), new RejectionsModule(seen)]);
        world.Submit(new Command(new NamespacedId(AbsentType), playerSlot: 0, targetTick: 0, sequence: 0, NotAPosting));

        world.Advance();

        Assert.That(seen, Is.EqualTo(new[]
        {
            (0L, Rejection(AbsentType, slot: 0, targetTick: 0, sequence: 0, CommandRejections.NoSuchCommandType)),
        }));
    }

    /// <summary>
    /// A system's own call is not a command: its verdict goes back to it and nowhere else (design
    /// section 4.7), so nothing a pack reads tells of it. The bug this catches is a rejection published
    /// wherever a validation refuses, which would fill a session's events with its own AI's refusals.
    /// </summary>
    [Test]
    public void Advance_WithASystemCallingAnActionThatRefusesItsInput_PublishesNoRejection()
    {
        using var host = new WorldHost();
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        CallingSystem? caller = null;
        var world = host.Build(
        [
            new PostingsModule((_, post) =>
            {
                caller = new CallingSystem(post, new Posting(Row: 0, Amount: 0));
                return
                [
                    new SystemDeclaration(new NamespacedId(Commands.Caller), SystemPhase.Update, caller)
                    {
                        Writes = [new NamespacedId(PostingsModule.Ledger)],
                    },
                ];
            }),
            new RejectionsModule(seen),
        ]);

        Trail.AdvanceTicks(world, ticks: 2);

        Assert.Multiple(() =>
        {
            Assert.That(caller!.Verdict.Reason.ToString(), Is.EqualTo(PostingAction.AmountNotPositive));
            Assert.That(seen, Is.Empty);
        });
    }

    // A rejection is read in the tick it happened and no later: the next tick starts with none, as every sim
    // event type does.
    [Test]
    public void Advance_AfterATickWithARejection_StartsTheNextTickWithNone()
    {
        using var host = new WorldHost();
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        var world = host.Build([new PostingsModule(), new RejectionsModule(seen)]);
        Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 0);
        Commands.Post(world, tick: 2, slot: 0, sequence: 0, row: 0, amount: 0);

        Trail.AdvanceTicks(world, ticks: 4);

        Assert.That(TicksOf(seen), Is.EqualTo(new long[] { 0, 2 }));
    }

    /// <summary>
    /// A system of ApplyCommands runs after the engine's command step, so it reads the rejections of the
    /// commands that step applied: the step is ordered before every module system of its phase.
    /// </summary>
    [Test]
    public void Advance_WithARejectedCommand_PublishesItBeforeEverySystemOfApplyCommands()
    {
        using var host = new WorldHost();
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        var world = host.Build([new PostingsModule(), new RejectionsModule(seen, SystemPhase.ApplyCommands)]);
        Commands.Post(world, tick: 0, slot: 1, sequence: 2, row: 0, amount: 0);

        world.Advance();

        Assert.That(seen, Is.EqualTo(new[]
        {
            (0L, Rejection(PostingsModule.Post, slot: 1, targetTick: 0, sequence: 2, PostingAction.AmountNotPositive)),
        }));
    }

    // A rejection names its command type and its reason by the key of the ID, which is the same number in
    // every process and on every machine.
    private static CommandRejected Rejection(
        string type, int slot, long targetTick, long sequence, string reason) =>
        new(new NamespacedId(type).Key, slot, targetTick, sequence, new NamespacedId(reason).Key);

    private static long[] TicksOf(List<(long Tick, CommandRejected Rejection)> seen) =>
        seen.ConvertAll(static read => read.Tick).ToArray();
}
