// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// One world of the mod's modules, built the way any host builds one: its dispatch desk with the tunable
/// and the command type over it, its workbench of entities, its floor as a grid, its stockroom and its
/// inspection. Built from the game's own pack alone when <c>withTheMod</c> is false, which is the
/// world a snapshot of the mod's is refused by.
/// </summary>
internal sealed class ModWorld : IDisposable
{
    // The mod's orders place three a tick and take each off two ticks later, so six of its entities are
    // live at once; the bound is above that, so the world hands IDs back and reuses them every tick.
    private const int MaximumLiveEntityIds = 16;

    /// <summary>How many widgets the mod's inspection looks at each tick in these worlds.</summary>
    private const int WidgetsInspectedATick = 8;

    private readonly MemoryStream _written = new();
    private readonly MetricSampler _metrics = new(capacity: 4);
    private readonly JsonLinesLog _log;
    private readonly JobScheduler _jobs;
    private readonly WorldBuilder _builder;

    internal ModWorld(
        int threads = 1, int hashTickCapacity = 64, bool withTheMod = true, IModule? alsoLoading = null)
    {
        var time = TimeProvider.System;
        _jobs = new JobScheduler(threads);
        _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
        Modules = withTheMod ? TheModsModules(alsoLoading) : [new GamePackModule()];
        _builder = new WorldBuilder(Modules)
        {
            Seed = new WorldSeed(20_261_211),
            Time = time,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(time, capacity: 64),
            Jobs = _jobs,
            ChunkSize = 4,
            MaximumLiveEntityIds = MaximumLiveEntityIds,
            TimedTickCapacity = 8,
            CheckpointInterval = 1,
            HashTickCapacity = hashTickCapacity,
            EventCapacity = 64,
            CommandCapacity = 32,
            CommandPayloadByteCapacity = 1024,
            CommandPayloadByteLimit = 64,
        };
        World = _builder.Build();
    }

    internal World World { get; }

    /// <summary>What this world was built from, for a test that records a run of it as a replay.</summary>
    internal ReplayWorldInputs Inputs => ReplayWorldInputs.Of(_builder);


    /// <summary>
    /// The modules this world was built from, which are what a peer of it claims to the others at the start
    /// of a session: a claim is of the modules a world holds, not of the catalog a host picked them from.
    /// </summary>
    internal IReadOnlyList<IModule> Modules { get; }

    internal void Advance(int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            World.Advance();
        }
    }

    internal void AdvanceTo(long tick)
    {
        while (World.Tick < tick)
        {
            World.Advance();
        }
    }

    internal void Dispatch(long tick, int lane, long crates) =>
        World.Submit(
            DispatchModule.Dispatch,
            playerSlot: 0,
            tick,
            sequence: 0,
            new Dispatch(lane, crates),
            TestMod.Dispatch.Write);

    internal void SetCratesATick(long tick, long crates) =>
        World.Submit(
            new NamespacedId(Tunables.CommandType),
            playerSlot: 0,
            tick,
            sequence: 0,
            SetTunable.Of(DispatchModule.CratesATick, crates),
            SetTunable.Write);

    internal long Dispatched(int lane) =>
        ((TableStore)World.GetStore(DispatchModule.Desk)).Read<long>(DispatchModule.CratesColumn)[lane];

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
        _written.Dispose();
    }

    // The mod's own modules, and any module a test loads beside them the way a mod is loaded: the stores a
    // snapshot keeps are the ones these registered.
    private static IModule[] TheModsModules(IModule? alsoLoading)
    {
        IModule[] theMods =
        [
            new DispatchModule(),
            new OrdersModule(),
            new FloorModule(),
            new StockroomModule(),
            new InspectionModule(WidgetsInspectedATick),
        ];

        return alsoLoading is null ? theMods : [.. theMods, alsoLoading];
    }
}
