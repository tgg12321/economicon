// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The binding between the rules a content pack was loaded with and the state of a world: that a system
/// evaluating a def's rule over its store's rows gets what the same rule gives outside any world, that a
/// world carries the rules of its load, that a tick of it allocates nothing, and that a value bound wrongly
/// or left unbound, and rows that are not rows of the store, are refused with a message naming them.
/// </summary>
// Allocation.Measure counts one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class RuleBindingTests
{
    // The ticks of the allocation proof: a handful, because a tick here evaluates 300 rows of one rule.
    private const int WarmUpTicks = 5;
    private const int MeasuredTicks = 20;

    /// <summary>
    /// A system that evaluates a def's compiled rule over the rows of its own store leaves every row the
    /// number the same rule gives for the same values with no world in sight.
    /// </summary>
    [Test]
    public void Tick_ASystemEvaluatingARuleOverItsStoresRows_GivesTheSameResultsAsOutsideAWorld()
    {
        using var host = new PricingWorld();
        var world = host.Build();

        world.Advance();

        var prices = host.Prices();
        Assert.Multiple(() =>
        {
            Assert.That(prices, Is.EqualTo(host.EvaluatedOutsideAWorld()));

            // The rule did something: a row's cost and freight are not both zero.
            Assert.That(prices[1], Is.Not.Zero);
        });
    }

    /// <summary>
    /// A world carries the compiled rules of the load it was built from, and a module finds a def's rule by
    /// that def and the field it was written on.
    /// </summary>
    [Test]
    public void Build_AWorldBuiltFromALoad_CarriesItsRulesAndFindsADefsRuleByDefAndField()
    {
        using var host = new PricingWorld();

        var world = host.Build();

        Assert.Multiple(() =>
        {
            Assert.That(world.Rules.Compiled, Is.SameAs(host.Load.Rules));
            Assert.That(
                world.Rules.Compiled.TryFind(new NamespacedId(PricingPack.Priced), PricingPack.Field, out var rule),
                Is.True);
            Assert.That(rule?.Type, Is.EqualTo(RuleValueType.Fixed64));
        });
    }

    /// <summary>
    /// Evaluating the rule over every row of the store, inside the tick, allocates nothing once the buffers
    /// the module made are warm. A byte here is a byte every tick of a game would allocate (goal.md,
    /// <c>Performance</c>).
    /// </summary>
    [Test]
    public void Tick_EvaluatingOverARunOfRows_AllocatesNothing()
    {
        using var host = new PricingWorld();
        var world = host.Build();

        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(world.Tick, Is.EqualTo(WarmUpTicks + MeasuredTicks));
        });
    }

    /// <summary>
    /// A rule is evaluated over one run of its store's rows: rows past the store's last one are refused, and
    /// the refusal names the value, the store and the rows asked for.
    /// </summary>
    [Test]
    public void Column_RowsOutsideTheStoresRows_RefusesNamingWhatWasAsked()
    {
        using var host = new PricingWorld();
        var world = host.Build();
        var cost = host.NumberOf(PricingModule.Cost);

        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => _ = world.Rules.Column(cost, PricingModule.Rows - 1, 2).Length);

        Assert.That(
            refusal.Message,
            Does.Contain(PricingModule.Cost).And.Contain("pricing:goods").And.Contain("2 rows from row 299")
                .And.Contain("300 rows"));
    }

    /// <summary>A module that binds a value no module registered fails the load, named.</summary>
    [Test]
    public void BindRuleValue_ANameNoModuleRegistered_FailsTheLoad()
    {
        using var host = new PricingWorld(PricingBinding.ANameNoModuleRegistered);

        var refusal = Assert.Throws<WorldLoadException>(() => host.Build());

        Assert.That(refusal.Message, Does.Contain("pricing:base").And.Contain("pricing.carriage"));
    }

    /// <summary>A fixed-point value bound to a whole-number column fails the load, naming both types.</summary>
    [Test]
    public void BindRuleValue_AColumnOfAnotherType_FailsTheLoad()
    {
        using var host = new PricingWorld(PricingBinding.AColumnOfAnotherType);

        var refusal = Assert.Throws<WorldLoadException>(() => host.Build());

        Assert.That(refusal.Message, Does.Contain(PricingModule.Cost).And.Contain("Int64").And.Contain("Fixed64"));
    }

    /// <summary>
    /// A value that is true or false has no column to be bound to: a condition is a rule of its own, worked
    /// out from the numbers, and no table store holds one.
    /// </summary>
    [Test]
    public void BindRuleValue_ATrueOrFalseValue_FailsTheLoad()
    {
        using var host = new PricingWorld(PricingBinding.ATrueOrFalseValue);

        var refusal = Assert.Throws<WorldLoadException>(() => host.Build());

        Assert.That(refusal.Message, Does.Contain(PricingModule.Closed).And.Contain("true or false"));
    }

    /// <summary>A value bound twice fails the load: one value's rows live in one column.</summary>
    [Test]
    public void BindRuleValue_AValueBoundTwice_FailsTheLoad()
    {
        using var host = new PricingWorld(PricingBinding.TheSameValueTwice);

        var refusal = Assert.Throws<WorldLoadException>(() => host.Build());

        Assert.That(refusal.Message, Does.Contain(PricingModule.Cost).And.Contain("already bound"));
    }

    /// <summary>
    /// A rule that names a value no module of the world bound could only fail in a tick, so the world is
    /// never built, and the refusal names the def, the field and the value.
    /// </summary>
    [Test]
    public void Build_ARuleNamingAValueNoModuleBound_FailsTheLoad()
    {
        using var host = new PricingWorld(PricingBinding.NothingAtAll);

        var refusal = Assert.Throws<WorldLoadException>(() => host.Build());

        Assert.That(
            refusal.Message,
            Does.Contain(PricingPack.Priced).And.Contain(PricingPack.Field).And.Contain(PricingModule.Cost));
    }

    /// <summary>A world of the pricing module alone, built from the pricing pack's load.</summary>
    private sealed class PricingWorld : IDisposable
    {
        private readonly PricingPack _pack;
        private readonly JobScheduler _jobs = new(threadCount: 1);
        private readonly JsonLinesLog _log = new(Stream.Null, world: 1, LogLevel.Information);
        private readonly MetricSampler _metrics = new(capacity: 8);

        internal PricingWorld(PricingBinding binding = PricingBinding.AsRegistered)
        {
            _pack = PricingPack.Writing();
            Module = new PricingModule(binding);
            Load = _pack.Loaded(Module);
        }

        internal PricingModule Module { get; }

        internal ContentLoad Load { get; }

        /// <summary>The world this host builds, which every binding but one gets as far as.</summary>
        internal World Build() => new WorldBuilder([Module])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 8),
            Jobs = _jobs,
            Defs = Load.Database ?? throw new InvalidOperationException("The pricing pack loaded no defs."),
            Rules = Load.Rules,
            ChunkSize = 1_024,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 1,
            CheckpointInterval = 1,
            HashTickCapacity = 2,
            CommandCapacity = 1,
            CommandPayloadByteCapacity = 8,
            EventCapacity = 1,
        }.Build();

        /// <summary>What the system left in the store's result column, row by row.</summary>
        internal long[] Prices()
        {
            var goods = Module.Goods ?? throw new InvalidOperationException("The module registered no store.");
            return MemoryMarshal.Cast<Fixed64, long>(goods.Read<Fixed64>(PricingModule.PriceColumn)).ToArray();
        }

        /// <summary>The same rule over the same values, evaluated with no world: what the world must match.</summary>
        internal long[] EvaluatedOutsideAWorld()
        {
            if (!Load.Rules.TryFind(new NamespacedId(PricingPack.Priced), PricingPack.Field, out var rule))
            {
                throw new InvalidOperationException("The pricing pack compiled no rule.");
            }

            var columns = new long[Load.Rules.Values.Values.Length][];
            for (var value = 0; value < columns.Length; value++)
            {
                columns[value] = new long[PricingModule.Rows];
            }

            for (var row = 0; row < PricingModule.Rows; row++)
            {
                columns[NumberOf(PricingModule.Cost)][row] = PricingModule.CostOfRow(row);
                columns[NumberOf(PricingModule.Freight)][row] = PricingModule.FreightOfEveryRow;
            }

            var results = new long[PricingModule.Rows];
            var table = new Columns(columns);
            rule.Evaluate(
                ref table,
                firstRow: 0,
                PricingModule.Rows,
                new long[rule.ScratchLength],
                results,
                new int[PricingModule.Rows]);
            return results;
        }

        /// <summary>The number the load gave a value, which is what a rule asks the binding for.</summary>
        internal int NumberOf(string name) => Load.Rules.Values.TryNumberOf(name, out var number)
            ? number
            : throw new InvalidOperationException($"The load registered no rule value called '{name}'.");

        public void Dispose()
        {
            _jobs.Dispose();
            _log.Dispose();
            _pack.Dispose();
        }

        // Rule values outside a world: plain arrays, one a value, numbered as the load numbered them.
        private readonly struct Columns(long[][] columns) : IRuleValues
        {
            public ReadOnlySpan<long> Column(int value, int firstRow, int count) =>
                columns[value].AsSpan(firstRow, count);
        }
    }
}
