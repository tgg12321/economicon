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
        var postings = new PostingsModule(ledger =>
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
}
