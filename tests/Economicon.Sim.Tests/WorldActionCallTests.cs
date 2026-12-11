// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system runs an action directly, as an AI system does: the same validation against the same state, the
/// same change to the world and the same verdict a command of that action's type gets (design section 4.7).
/// The call is the system's own, so nothing about it is queued, written to the log or counted as a command:
/// the reason goes back to the system that asked.
/// </summary>
public class WorldActionCallTests
{
    private const int Ticks = 3;
    private const int Row = 0;
    private const long Accepted = 7;

    // What the posting action refuses: an amount that is not a digit of its own.
    private const long Refused = 0;

    /// <summary>
    /// The same input through the two paths, tick for tick. The bug this catches is a command path that does
    /// more or less than the action itself: a system's call has to leave the world where a command leaves it.
    /// </summary>
    [Test]
    public void Run_CalledByASystemWithAnInputTheActionAccepts_LeavesTheTrailOfAWorldGivenTheSameCommand()
    {
        using var callingHost = new WorldHost();
        using var commandedHost = new WorldHost();
        var (calling, caller) = Commands.CallingWorld(callingHost, new Posting(Row, Accepted));
        var commanded = commandedHost.Build([new PostingsModule()]);
        for (var tick = 0; tick < Ticks; tick++)
        {
            Commands.Post(commanded, tick, slot: 0, sequence: 0, Row, Accepted);
        }

        Trail.AdvanceInTurn(calling, commanded, Ticks);

        Assert.Multiple(() =>
        {
            Assert.That(
                Trail.FirstDifference(Trail.EntriesOf(calling), Trail.EntriesOf(commanded)), Is.EqualTo(-1));
            Assert.That(caller.Verdict.IsAccepted, Is.True);
            Assert.That(caller.Calls, Is.EqualTo(Ticks));
        });
    }

    /// <summary>
    /// A refused call changes nothing, as a refused command does, and the reason reaches the system instead
    /// of the log. The bug this catches is an action whose apply step runs whatever the verdict when the
    /// caller is a system rather than the command step.
    /// </summary>
    [Test]
    public void Run_CalledByASystemWithAnInputTheActionRefuses_LeavesTheTrailOfAWorldGivenNoCommand()
    {
        using var callingHost = new WorldHost();
        using var quietHost = new WorldHost();
        var (calling, caller) = Commands.CallingWorld(callingHost, new Posting(Row, Refused));
        var quiet = quietHost.Build([new PostingsModule()]);

        Trail.AdvanceInTurn(calling, quiet, Ticks);

        Assert.Multiple(() =>
        {
            Assert.That(Trail.FirstDifference(Trail.EntriesOf(calling), Trail.EntriesOf(quiet)), Is.EqualTo(-1));
            Assert.That(caller.Verdict.IsAccepted, Is.False);
            Assert.That(caller.Verdict.Reason, Is.EqualTo(new NamespacedId(PostingAction.AmountNotPositive)));
        });
    }

    /// <summary>
    /// A system's call is not a command: AI is never logged or replayed (design section 4.7). The bug this
    /// catches is a direct call routed through the queue or counted among a tick's commands, which would put
    /// the AI of every tick into a session's command log.
    /// </summary>
    [TestCase(Accepted)]
    [TestCase(Refused)]
    public void Run_CalledByASystem_QueuesNothingWritesNoLineAndCountsInNeitherCommandSeries(long amount)
    {
        using var host = new WorldHost();
        var (world, caller) = Commands.CallingWorld(host, new Posting(Row, amount));

        Trail.AdvanceTicks(world, Ticks);

        Assert.Multiple(() =>
        {
            Assert.That(caller.Calls, Is.EqualTo(Ticks));
            Assert.That(world.QueuedCommandCount, Is.Zero);
            Assert.That(host.Lines(), Is.Empty);
            Assert.That(Commands.SamplesOf(host, Commands.AppliedSeries), Is.All.Zero);
            Assert.That(Commands.SamplesOf(host, Commands.RejectedSeries), Is.All.Zero);
        });
    }
}
