// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in for a C# mod (testmods/TestMod) states a rule its world must keep and has it checked exactly
/// as the engine's own are: registered through the public API of Economicon.Sim alone, listed on the world,
/// and reported under the mod's own IDs when the mod's work breaks it or cannot hold one of its numbers.
/// </summary>
public class TestModRuleTests
{
    // The widgets the workshop has room for in one tick, which is also the tick its batch first passes:
    // tick n builds n + 1 widgets, so a workshop with room for four fails on tick four.
    private const int Capacity = 4;

    private const int TicksTheRuleHolds = 10;

    private static readonly DateTimeOffset Now = new(2026, 12, 6, 21, 5, 7, TimeSpan.Zero);

    [Test]
    public void World_OfTheMod_ListsTheModsRuleUnderItsOwnIdAndModule()
    {
        using var host = new ModHost();
        var world = host.Build(new WorkshopModule());

        Assert.Multiple(() =>
        {
            Assert.That(world.InvariantCount, Is.EqualTo(1));
            Assert.That(world.GetInvariant(0).Id, Is.EqualTo(new NamespacedId("testmod:within-capacity")));
            Assert.That(world.GetInvariant(0).Module, Is.EqualTo(new NamespacedId("testmod:mod")));
        });
    }

    [Test]
    public void Advance_WithTheModsRuleKept_RunsEveryTickAndChecksIt()
    {
        using var host = new ModHost(checkInterval: 1);
        var world = host.Build(new WorkshopModule { Capacity = TicksTheRuleHolds });

        // Ticks 0 to 9 build one to ten widgets, which is what the workshop has room for.
        for (var tick = 0; tick < TicksTheRuleHolds; tick++)
        {
            world.Advance();
        }

        Assert.That(world.Tick, Is.EqualTo(TicksTheRuleHolds));
    }

    [Test]
    public void Advance_WithTheModsRuleBrokenOnTheTickTheTestPicked_ReportsItUnderTheModsIds()
    {
        using var host = new ModHost(checkInterval: 1);
        var world = host.Build(new WorkshopModule { Capacity = Capacity });

        for (var tick = 0; tick < Capacity; tick++)
        {
            world.Advance();
        }

        var failed = Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(failed!.Tick, Is.EqualTo(Capacity));
            Assert.That(failed.Failures, Has.Count.EqualTo(1));
            Assert.That(failed.Failures[0].Invariant, Is.EqualTo(new NamespacedId("testmod:within-capacity")));
            Assert.That(failed.Failures[0].Module, Is.EqualTo(new NamespacedId("testmod:mod")));
            Assert.That(failed.Failures[0].Message, Is.EqualTo(
                "the workshop built 5 widgets on tick 4, more than the 4 it has room for"));
        });
    }

    [Test]
    public void Advance_WithTheModsSystemOverflowing_ReportsItNamingThatSystem()
    {
        using var host = new ModHost(checkInterval: 1);

        // A workshop that has already built every widget a long holds cannot add this tick's batch to the
        // total, which is the mod's own use of the engine's money arithmetic failing rather than wrapping.
        var world = host.Build(new WorkshopModule { WidgetsAlreadyBuilt = long.MaxValue });

        var failed = Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(failed!.Failures[0].Invariant, Is.EqualTo(InvariantFailure.Overflow));
            Assert.That(failed.Failures[0].Source, Is.EqualTo(WorkshopModule.System));
            Assert.That(failed.Failures[0].Module, Is.EqualTo(new NamespacedId("testmod:mod")));
            Assert.That(failed.InnerException, Is.TypeOf<OverflowException>());
            Assert.That(failed.Message, Is.EqualTo(
                "System 'testmod:workshop' of module 'testmod:mod' overflowed on tick 0, which breaks the "
                + "world's rule 'engine:overflow': DMath Add overflowed: the exact sum is outside the range "
                + "a long holds."));
        });
    }

    // What a host hands the world the mod joins, with the engine module the mod depends on beside it.
    private sealed class ModHost(int checkInterval = 0) : IDisposable
    {
        private readonly FakeClock _time = new(Now);
        private readonly MetricSampler _metrics = new(capacity: 1);

        internal World Build(IModule mod) =>
            DiagWorld.Of(
                [new DiagModule(), mod],
                _time,
                new Profiler(_time, capacity: 1),
                _metrics,
                new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
                checkInterval: checkInterval);

        public void Dispose() => _metrics.Dispose();
    }
}
