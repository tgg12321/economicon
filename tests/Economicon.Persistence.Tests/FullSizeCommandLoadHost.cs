// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The <c>command-load</c> world at the size <c>econ bench</c> runs it: <c>core-load</c>'s hundred thousand
/// entities with their churn beside the command module's thousand orders and ten thousand sim events a tick
/// (src/Economicon.Cli/EngineSuite.CommandLoad.cs). The slow-tier continuation run uses it; the fast-tier
/// runs use <see cref="SnapshotHost"/>'s small world.
/// </summary>
internal sealed class FullSizeCommandLoadHost : IDisposable
{
    private readonly JobScheduler _jobs;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly StandingClock _time = new();
    private readonly int _hashTickCapacity;

    internal FullSizeCommandLoadHost(int threads, int hashTickCapacity)
    {
        _jobs = new JobScheduler(threads);
        _hashTickCapacity = hashTickCapacity;

        // To nowhere, as every world scenario's log goes: a tick pays for writing each of its hundred
        // rejection lines and not for a disk.
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information, CommandLoadModule.LogLinesPerTick);
        _metrics = new MetricSampler(capacity: 8);
    }

    /// <summary>The world, with its entities filled in as a scenario pass fills them before it measures.</summary>
    internal World BuildAndFill()
    {
        var load = new CoreLoadModule();
        var world = new WorldBuilder([load, new CommandLoadModule()])
        {
            Seed = new WorldSeed(20_261_211),
            Time = _time,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(_time, capacity: 8),
            Jobs = _jobs,
            ChunkSize = CoreLoadModule.ScenarioChunkSize,
            MaximumLiveEntityIds = load.Entities,
            StartingEntityRows = load.EntitiesPerArchetype,
            StartingEntityCommands = load.ChurnPerTick,
            TimedTickCapacity = 8,
            CheckpointInterval = 1,
            HashTickCapacity = _hashTickCapacity,
            CommandCapacity = CommandLoadModule.OrdersPerTick,
            CommandPayloadByteCapacity = CommandLoadModule.OrdersPerTick * CommandLoadOrder.ByteCount,
            EventCapacity = CommandLoadModule.EventsPerTick,
        }.Build();

        for (var fill = 0; fill < load.FillTicks; fill++)
        {
            world.Advance();
        }

        return world;
    }

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }
}
