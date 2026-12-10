// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// A number a tick could not hold is a rule the world broke, not an error of the engine's, while the world is
// checking its rules: what reports it, what the report carries, and what a world that is not checking does
// with the same overflow instead.
public class WorldOverflowTests
{
    private const string NoCulture = WhileTheCultureIs.Invariant;

    // The engine's own ID for an overflow: the rule that every tick's arithmetic stays in range.
    private static readonly NamespacedId Overflow = new("engine:overflow");

    private static readonly NamespacedId Module = new("a:mod");
    private static readonly NamespacedId System = new("a:counts");
    private static readonly NamespacedId Rule = new("core:money");

    [Test]
    public void Advance_WithASystemThatOverflowsOnATickNoCheckRunsOn_ReportsItAsABrokenRule()
    {
        using var host = new WorldHost(checkInterval: 7);
        var world = host.Build([OneSystem(new Overflowing(OverflowSource.MoneyHelper, onTick: 3))]);

        Advance(world, 3);
        var failed = Assert.Throws<InvariantFailedException>(world.Advance);

        // Tick 3 is no multiple of seven, so no check of its own runs on it: an overflow is reported on the
        // tick it happened on whether that tick is checked or not.
        Assert.Multiple(() =>
        {
            Assert.That(failed!.Tick, Is.EqualTo(3));
            Assert.That(failed.Failures, Has.Count.EqualTo(1));
            Assert.That(failed.Failures[0].Invariant, Is.EqualTo(Overflow));
            Assert.That(failed.Failures[0].Source, Is.EqualTo(System));
            Assert.That(failed.Failures[0].Module, Is.EqualTo(Module));
            Assert.That(failed.Failures[0].Tick, Is.EqualTo(3));
            Assert.That(failed.InnerException, Is.TypeOf<OverflowException>());
            Assert.That(failed.Failures[0].Message, Is.EqualTo(failed.InnerException!.Message));
        });
    }

    [TestCase(
        OverflowSource.Fixed64Arithmetic,
        "Fixed64 multiply overflowed: the exact result is outside the range a Fixed64 holds.")]
    [TestCase(
        OverflowSource.MoneyHelper,
        "DMath Add overflowed: the exact sum is outside the range a long holds.")]
    [TestCase(OverflowSource.CheckedLong, "Arithmetic operation resulted in an overflow.")]
    public void Advance_WithASystemThatOverflows_CarriesTheMessageOfTheOperationThatOverflowed(
        OverflowSource source, string said)
    {
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build([OneSystem(new Overflowing(source))]);

        var failed = Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(failed!.Failures[0].Source, Is.EqualTo(System));
            Assert.That(failed.Failures[0].Message, Is.EqualTo(said));
            Assert.That(failed.Message, Is.EqualTo(
                $"System 'a:counts' of module 'a:mod' overflowed on tick 0, which breaks the world's rule "
                + $"'engine:overflow': {said}"));
        });
    }

    [Test]
    public void Advance_WithAnInvariantThatOverflows_ReportsItAgainstTheInvariantAndNotTheLastSystem()
    {
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build(
            [
                new SystemsModule(
                    "b:other", [new SystemDeclaration(new("b:runs"), SystemPhase.Update, new NothingSystem())]),
                new InvariantsModule(
                    Module.ToString(),
                    [InvariantsModule.Invariant(Rule.ToString(), new Overflowing(OverflowSource.CheckedLong))]),
            ]);

        var failed = Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(failed!.Failures[0].Invariant, Is.EqualTo(Overflow));
            Assert.That(failed.Failures[0].Source, Is.EqualTo(Rule));
            Assert.That(failed.Failures[0].Module, Is.EqualTo(Module));
            Assert.That(failed.InnerException, Is.TypeOf<OverflowException>());
            Assert.That(failed.Message, Is.EqualTo(
                "Invariant 'core:money' of module 'a:mod' overflowed on tick 0, which breaks the world's "
                + "rule 'engine:overflow': Arithmetic operation resulted in an overflow."));
        });
    }

    [TestCase(NoCulture)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void Advance_WithASystemThatOverflows_SaysTheSameInEveryRunAndCulture(string culture)
    {
        using var firstHost = new WorldHost(checkInterval: 1);
        using var secondHost = new WorldHost(checkInterval: 1);
        var first = firstHost.Build([OneSystem(new Overflowing(OverflowSource.MoneyHelper))]);
        var second = secondHost.Build([OneSystem(new Overflowing(OverflowSource.MoneyHelper))]);

        using var _ = new WhileTheCultureIs(culture);
        var one = Assert.Throws<InvariantFailedException>(first.Advance);
        var other = Assert.Throws<InvariantFailedException>(second.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(one!.Message, Is.EqualTo(
                "System 'a:counts' of module 'a:mod' overflowed on tick 0, which breaks the world's rule "
                + "'engine:overflow': DMath Add overflowed: the exact sum is outside the range a long holds."));
            Assert.That(other!.Message, Is.EqualTo(one.Message));
        });
    }

    // A chunk that overflows on a worker thread reaches the tick's own thread as the exception the chunk
    // threw (the scheduler rethrows the lowest-numbered failing chunk's), so the handler round the system's
    // run is what reports it, and it is reported against the system that scheduled the work: that is the
    // part of the world a reader has to go and look at.
    [TestCase(2)]
    [TestCase(4)]
    public void Advance_WithAChunkThatOverflowsOnAWorker_ReportsItAgainstTheSystemThatScheduledIt(int threads)
    {
        using var host = new WorldHost(threads: threads, chunkSize: 4, checkInterval: 1);
        var chunks = new OverflowingChunks(threads);
        var world = host.Build([OneSystem(chunks)]);

        var failed = Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(chunks.OverflowedOnAWorker, Is.True);
            Assert.That(failed!.Failures, Has.Count.EqualTo(1));
            Assert.That(failed.Failures[0].Invariant, Is.EqualTo(Overflow));
            Assert.That(failed.Failures[0].Source, Is.EqualTo(System));
            Assert.That(failed.Failures[0].Module, Is.EqualTo(Module));
            Assert.That(failed.Failures[0].Tick, Is.Zero);
            Assert.That(failed.InnerException, Is.TypeOf<OverflowException>());
            Assert.That(
                failed.Failures[0].Message,
                Is.EqualTo("DMath Add overflowed: the exact sum is outside the range a long holds."));
        });
    }

    [Test]
    public void Advance_WithChecksOffAndASystemThatOverflows_LetsTheOverflowItselfEscape()
    {
        using var host = new WorldHost(checkInterval: 0);
        var world = host.Build([OneSystem(new Overflowing(OverflowSource.MoneyHelper))]);

        // A world that was given no rules to keep has none to break: the overflow still fails rather than
        // wrapping, and reaches the host as what the operation threw.
        var overflowed = Assert.Throws<OverflowException>(world.Advance);

        Assert.That(
            overflowed!.Message,
            Is.EqualTo("DMath Add overflowed: the exact sum is outside the range a long holds."));
    }

    [Test]
    public void Advance_WithASystemThatThrowsSomethingOtherThanAnOverflow_LetsItEscapeAsItIs()
    {
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build([OneSystem(new ThrowingSystem())]);

        // Only an overflow is a broken rule; every other exception out of a system stays an engine error.
        Assert.Throws<InvalidOperationException>(world.Advance);
    }

    [Test]
    public void Advance_WithASystemThatOverflows_LeavesTheTickUnfinished()
    {
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build([OneSystem(new Overflowing(OverflowSource.MoneyHelper, onTick: 2))]);

        Advance(world, 2);
        Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.That(world.Tick, Is.EqualTo(2));
    }

    // The one system of the worlds above, under the module and ID their failures are read against.
    private static SystemsModule OneSystem(ISystem system) =>
        new SystemsModule(
            Module.ToString(), [new SystemDeclaration(System, SystemPhase.Update, system)]);

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }
}
