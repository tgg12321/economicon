// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a host reads of the commands a tick refused: the same refusals the rejection event carries to the
/// sim's own packs, with the command type and the reason as the <c>pack:name</c> IDs they were refused
/// under, so what a run writes out names them and not a number nothing can resolve
/// (.claude/rules/moddability.md). A host has no module of its own to read an event with, and a reason's
/// key is a hash: without this a report could say that a command was refused but never why.
/// </summary>
public class WorldRejectedCommandTests
{
    private const string AbsentType = "a:absent";

    private static readonly byte[] NotAPosting = [1, 2, 3];

    /// <summary>
    /// Every field of a refusal, in the order the tick refused them: the bug this catches is a host told of
    /// one refusal when the tick made two, or one whose type and reason it cannot name.
    /// </summary>
    [Test]
    public void GetRejectedCommand_AfterATickThatRefusedCommands_NamesEachWithItsTypeAndReason()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 0);
        world.Submit(new Command(
            new NamespacedId(AbsentType), playerSlot: 1, targetTick: 0, sequence: 7, NotAPosting));

        world.Advance();

        Assert.That(RefusedBy(world), Is.EqualTo(new[]
        {
            new RejectedCommand(
                Tick: 0,
                PlayerSlot: 0,
                Sequence: 0,
                new NamespacedId(PostingsModule.Post),
                new NamespacedId(PostingAction.AmountNotPositive)),
            new RejectedCommand(
                Tick: 0,
                PlayerSlot: 1,
                Sequence: 7,
                new NamespacedId(AbsentType),
                new NamespacedId(CommandRejections.NoSuchCommandType)),
        }));
    }

    /// <summary>
    /// The refusals are of the last tick that ran and of no other: the bug this catches is a list that grows
    /// over a run, which would both lie to a host reading one tick and cost a long run its memory.
    /// </summary>
    [Test]
    public void RejectedCommandCount_AfterATickThatRefusedNone_IsZero()
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);
        Commands.Post(world, tick: 0, slot: 0, sequence: 0, row: 0, amount: 0);

        world.Advance();
        var afterTheRefusal = world.RejectedCommandCount;
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(afterTheRefusal, Is.EqualTo(1));
            Assert.That(world.RejectedCommandCount, Is.Zero);
        });
    }

    [TestCase(-1)]
    [TestCase(0)]
    public void GetRejectedCommand_OutsideTheRefusalsOfTheLastTick_Throws(int index)
    {
        using var host = new WorldHost();
        var world = host.Build([new PostingsModule()]);

        world.Advance();

        Assert.Throws<ArgumentOutOfRangeException>(() => world.GetRejectedCommand(index));
    }

    private static RejectedCommand[] RefusedBy(World world)
    {
        var refused = new RejectedCommand[world.RejectedCommandCount];
        for (var i = 0; i < refused.Length; i++)
        {
            refused[i] = world.GetRejectedCommand(i);
        }

        return refused;
    }
}
