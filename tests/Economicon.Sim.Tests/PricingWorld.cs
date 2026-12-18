// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Microsoft.Extensions.Logging;

namespace Economicon.Sim.Tests;

/// <summary>A world of the pricing module alone, built from the pricing pack's load.</summary>
internal sealed class PricingWorld : IDisposable
{
    private readonly PricingPack _pack;
    private readonly JobScheduler _jobs;
    private readonly JsonLinesLog _log = new(Stream.Null, world: 1, LogLevel.Information);
    private readonly MetricSampler _metrics = new(capacity: 8);

    private readonly int _failureCapacity;

    internal PricingWorld(
        PricingBinding binding = PricingBinding.AsRegistered,
        PricingEffects effects = PricingEffects.NoneAtAll,
        int threadCount = 1,
        int failureCapacity = 8,
        bool stopOnFailure = false)
    {
        _jobs = new JobScheduler(threadCount);
        _pack = PricingPack.Writing(effects: effects);
        Module = new PricingModule(binding, effects, stopOnFailure: stopOnFailure);
        Load = _pack.Loaded(Module);
        _failureCapacity = failureCapacity;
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
        RuleFailureCapacity = _failureCapacity,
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

    /// <summary>What the effects left in the store's stock column, row by row.</summary>
    internal long[] Stocks()
    {
        var goods = Module.Goods ?? throw new InvalidOperationException("The module registered no store.");
        return goods.Read<long>(PricingModule.StockColumn).ToArray();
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
