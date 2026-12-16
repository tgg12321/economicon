// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The <c>autosave-load</c> world at the size <c>econ bench</c> runs it: <c>core-load</c>'s hundred thousand
/// entities with their churn beside a thousand by thousand grid of four columns, which is the thirty-six
/// megabytes a save of it carries over a hundred and forty chunks
/// (src/Economicon.Cli/EngineSuite.AutosaveLoad.cs). The chunk count is the point: a world this size is the
/// only one whose save has many chunks to get in the wrong order or to leave out.
/// </summary>
internal sealed class FullSizeAutosaveLoadHost : IDisposable
{
    private readonly JobScheduler _jobs;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly StandingClock _time = new();

    internal FullSizeAutosaveLoadHost(int threads)
    {
        _jobs = new JobScheduler(threads);

        // To nowhere, as every world scenario's log goes: the ticks pay for their lines and not for a disk.
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 8);
    }

    /// <summary>The world, with its entities filled in as a scenario pass fills them before it measures.</summary>
    internal World BuildAndFill()
    {
        var load = new CoreLoadModule();
        var world = new WorldBuilder([load, new AutosaveLoadModule()])
        {
            Seed = new WorldSeed(1),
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

            // Every store hashed every tick, as the bench pass has them: the large grid is hashed once, after
            // the fill, because no system of its module declares a write to it (AutosaveLoadModule).
            CheckpointInterval = 1,
            HashTickCapacity = 1,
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
