// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// An effect whose rule cannot be worked out on a row abandons that row and nothing else: the world keeps
/// ticking, the rows that did have a result keep it, and the failure is reported once for the rule with the
/// tick, the system and the pack, file and line the compiler gave it.
/// </summary>
public class RuleFailureTests
{
    // Rows 0 to 4 cost 1.0 or less, so the pack's conditional add passes them by and its third effect
    // divides by -3 on them; every row after that is the one the third effect abandons.
    private const int RowsWithAResult = 5;

    // The stock a row that kept a result holds: the set of 4, then the failing effect's 100 // (4 - 7),
    // which floors to -34 and is the only result those rows take.
    private const long StockOfARowWithAResult = PricingPack.StockSetTo - 34;

    private const long StockOfAnAbandonedRow = PricingPack.StockSetTo + PricingPack.StockAdded;

    private static long AbandonedRows => PricingModule.Rows - RowsWithAResult;

    [Test]
    public void Advance_AnEffectThatDividesByZero_LeavesTheRowsThatHadAResultTheirResult()
    {
        using var host = new PricingWorld(effects: PricingEffects.AndOneThatFails);
        var world = host.Build();

        world.Advance();

        var stocks = host.Stocks();
        Assert.Multiple(() =>
        {
            Assert.That(stocks[..RowsWithAResult], Is.All.EqualTo(StockOfARowWithAResult), "rows with a result");
            Assert.That(stocks[RowsWithAResult..], Is.All.EqualTo(StockOfAnAbandonedRow), "abandoned rows");
        });
    }

    [Test]
    public void Advance_AnEffectThatDividesByZero_KeepsTheWorldTicking()
    {
        using var host = new PricingWorld(effects: PricingEffects.AndOneThatFails);
        var world = host.Build();

        world.Advance();
        world.Advance();
        world.Advance();

        Assert.That(world.Tick, Is.EqualTo(3));
    }

    [Test]
    public void Advance_AnEffectThatDividesByZero_ReportsItWithTickSystemPackFileAndLine()
    {
        using var host = new PricingWorld(effects: PricingEffects.AndOneThatFails);
        var world = host.Build();

        world.Advance();

        var failure = world.Rules.GetFailure(0);
        Assert.That(world.Rules.FailureCount, Is.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(failure.FirstTick, Is.EqualTo(0), "tick");
            Assert.That(failure.System.ToString(), Is.EqualTo(PricingModule.StockingSystemId), "system");
            Assert.That(failure.Rule.Kind, Is.EqualTo(RuleFailureKind.DivideByZero), "kind");
            Assert.That(failure.Rule.Operation, Is.EqualTo("FloorDivideLong"), "operation");
            Assert.That(failure.Rule.Position.Pack, Is.EqualTo(PricingPack.PackId), "pack");
            Assert.That(failure.Rule.Position.File, Is.EqualTo(PricingPack.StockingFile), "file");
            Assert.That(failure.Rule.Position.Line, Is.EqualTo(PricingPack.FailingLine), "line");
            Assert.That(failure.Rows, Is.EqualTo(AbandonedRows), "rows");
        });
    }

    [Test]
    public void Advance_ARuleThatFailsOnEveryTick_ReportsOneEntryCountingEveryRowItAbandoned()
    {
        using var host = new PricingWorld(effects: PricingEffects.AndOneThatFails);
        var world = host.Build();

        world.Advance();
        world.Advance();
        world.Advance();

        var failure = world.Rules.GetFailure(0);
        Assert.Multiple(() =>
        {
            Assert.That(world.Rules.FailureCount, Is.EqualTo(1), "entries");
            Assert.That(world.Rules.RowsAbandoned, Is.EqualTo(AbandonedRows * 3), "rows");
            Assert.That(failure.FirstTick, Is.EqualTo(0), "first tick");
            Assert.That(failure.LatestTick, Is.EqualTo(2), "latest tick");
            Assert.That(failure.Rows, Is.EqualTo(AbandonedRows * 3), "the entry's rows");
        });
    }

    [Test]
    public void Advance_AWorldWithNoRoomToHoldAFailure_CountsTheOnesItDropped()
    {
        using var host = new PricingWorld(effects: PricingEffects.AndOneThatFails, failureCapacity: 0);
        var world = host.Build();

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(world.Rules.FailureCount, Is.Zero, "entries");
            Assert.That(world.Rules.FailuresDropped, Is.EqualTo(1), "dropped");
            Assert.That(world.Rules.RowsAbandoned, Is.EqualTo(AbandonedRows), "rows");
        });
    }

    // Dropped counts occurrences, not rules: a failure turned away on every tick is counted on every one of
    // them, which is why the report's total is what the world holds and never holds this number.
    [Test]
    public void Advance_AWorldWithNoRoomToHoldAFailureFailingEveryTick_CountsItOnEveryTick()
    {
        using var host = new PricingWorld(effects: PricingEffects.AndOneThatFails, failureCapacity: 0);
        var world = host.Build();

        world.Advance();
        world.Advance();
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(world.Rules.FailureCount, Is.Zero, "entries");
            Assert.That(world.Rules.FailuresDropped, Is.EqualTo(3), "dropped");
            Assert.That(world.Rules.RowsAbandoned, Is.EqualTo(AbandonedRows * 3), "rows");
        });
    }

    [Test]
    public void Advance_ASystemThatStopsOnAFailure_FaultsTheWorldWithTheFailureStillReported()
    {
        using var host = new PricingWorld(effects: PricingEffects.AndOneThatFails, stopOnFailure: true);
        var world = host.Build();

        Assert.Throws<InvalidOperationException>(world.Advance);
        Assert.Multiple(() =>
        {
            Assert.That(world.Fault, Is.Not.Null, "the fault");
            Assert.That(world.Rules.FailureCount, Is.EqualTo(1), "entries");
            Assert.That(world.Rules.GetFailure(0).Rows, Is.EqualTo(AbandonedRows), "rows");
        });
    }
}
