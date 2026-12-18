// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The binding between the effects a content pack was loaded with and the state of a world: that a system
/// applying them changes the rows of the value they target, that the store check refuses an effect the
/// running system did not declare to write and one written with no system running at all, and that a world
/// whose system applies effects hashes the same however many threads run it.
/// </summary>
// Allocation.Measure counts one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class RuleEffectBindingTests
{
    // The rows a condition on the cost leaves out: cost is a quarter a row, and the gate asks for over one.
    private const int RowsTheGateRefuses = 5;

    // The ticks of the allocation proof: a handful, because a tick here applies two effects over 300 rows.
    private const int WarmUpTicks = 5;
    private const int MeasuredTicks = 20;

    /// <summary>
    /// A system that applies a value's effects over its store's rows leaves every row what the pack's set and
    /// add say, with the add on the rows its condition accepts and on no other.
    /// </summary>
    [Test]
    public void Tick_ASystemApplyingEffects_ChangesTheRowsOfTheValueTheyTarget()
    {
        using var host = new PricingWorld(effects: PricingEffects.AsItsSystemDeclared);
        var world = host.Build();

        world.Advance();

        var stocks = host.Stocks();
        Assert.Multiple(() =>
        {
            Assert.That(stocks[0], Is.EqualTo(PricingPack.StockSetTo));
            Assert.That(stocks[RowsTheGateRefuses - 1], Is.EqualTo(PricingPack.StockSetTo));
            Assert.That(stocks[RowsTheGateRefuses], Is.EqualTo(PricingPack.StockSetTo + PricingPack.StockAdded));
            Assert.That(
                stocks[PricingModule.Rows - 1],
                Is.EqualTo(PricingPack.StockSetTo + PricingPack.StockAdded));
        });
    }

    /// <summary>
    /// An effect on a store its system declared only to read is refused by the world's own store check, which
    /// names the system and the store, and the rows it would have changed stay as they were.
    /// </summary>
    [Test]
    public void Tick_ASystemThatDeclaredOnlyToReadItsStore_IsRefusedWhenAnEffectWrites()
    {
        using var host = new PricingWorld(effects: PricingEffects.WithoutDeclaringTheWrite);
        var world = host.Build();

        var refusal = Assert.Throws<StoreAccessException>(() => world.Advance());

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("pricing:stocking").And.Contain("pricing:goods"));
            Assert.That(host.Stocks(), Is.All.Zero);
        });
    }

    /// <summary>
    /// Nothing applies an effect outside a tick: asking the world's rules where a value's rows are while no
    /// system is running is refused, and the rows stay as the module left them.
    /// </summary>
    [Test]
    public void Target_OutsideAnySystemsRun_IsRefusedAndWritesNothing()
    {
        using var host = new PricingWorld(effects: PricingEffects.AsItsSystemDeclared);
        var world = host.Build();
        var stock = host.NumberOf(PricingModule.Stock);

        var refusal = Assert.Throws<StoreAccessException>(
            () => world.Rules.Target(stock, firstRow: 0, PricingModule.Rows));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("pricing:goods").And.Contain("no system is running"));
            Assert.That(host.Stocks(), Is.All.Zero);
        });
    }

    /// <summary>
    /// Applying a value's effects over every row of the store, inside the tick, allocates nothing once the
    /// buffers the module made are warm (goal.md, <c>Performance</c>).
    /// </summary>
    [Test]
    public void Tick_ApplyingEffectsOverARunOfRows_AllocatesNothing()
    {
        using var host = new PricingWorld(effects: PricingEffects.AsItsSystemDeclared);
        var world = host.Build();

        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(world.Tick, Is.EqualTo(WarmUpTicks + MeasuredTicks));
        });
    }

    /// <summary>
    /// A world whose system applies effects gives the same state hash at one thread and at eight, and the
    /// same hash again on a second run of the same seed (goal.md, <c>Done when</c>).
    /// </summary>
    [Test]
    public void Advance_AWorldApplyingEffects_HashesTheSameAtOneAndEightThreadsAndOverTwoRuns()
    {
        var onOneThread = HashOfARun(threadCount: 1);
        var onOneThreadAgain = HashOfARun(threadCount: 1);
        var onEightThreads = HashOfARun(threadCount: 8);

        Assert.Multiple(() =>
        {
            Assert.That(onOneThreadAgain, Is.EqualTo(onOneThread));
            Assert.That(onEightThreads, Is.EqualTo(onOneThread));
            Assert.That(onOneThread, Is.Not.Zero);
        });
    }

    private static ulong HashOfARun(int threadCount)
    {
        using var host = new PricingWorld(effects: PricingEffects.AsItsSystemDeclared, threadCount: threadCount);
        var world = host.Build();
        world.Advance();
        world.Advance();
        return world.FinalStateHash();
    }
}
