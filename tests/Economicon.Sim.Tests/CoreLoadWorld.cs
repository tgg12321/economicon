// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;

using Microsoft.Extensions.Logging;

namespace Economicon.Sim.Tests;

/// <summary>
/// A world of the <c>core-load</c> module, with whatever module a caller wants beside it, built the way the
/// benchmark suite builds one: its tables start at the rows they hold, its command buffer at the commands a
/// tick records, and every store is hashed every tick. It makes a scheduler of its own unless the caller
/// hands it a pool several worlds share, which stays the caller's to dispose. It checks its systems' store
/// access unless the caller says otherwise, and takes a check interval for a caller that wants one whatever
/// that switch says.
/// </summary>
internal sealed class CoreLoadWorld : IDisposable
{
    private readonly JobScheduler? _ownJobs;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;

    internal CoreLoadWorld(
        CoreLoadModule module, int threads, int chunkSize, int hashTicks = 128, ulong seed = 1,
        JobScheduler? sharedJobs = null, IReadOnlyList<IModule>? beside = null, int timedTicks = 1,
        bool checksStoreAccess = true, int? checkInterval = null, DefDatabase? defs = null)
    {
        _ownJobs = sharedJobs is null ? new JobScheduler(threads) : null;
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 4);
        World = new WorldBuilder([module, .. beside ?? []])
        {
            Seed = new WorldSeed(seed),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 4),
            Jobs = sharedJobs ?? _ownJobs!,
            Defs = defs ?? DefDatabase.None(),
            ChunkSize = chunkSize,
            MaximumLiveEntityIds = module.Entities,
            StartingEntityRows = module.EntitiesPerArchetype,
            StartingEntityCommands = module.ChurnPerTick,
            TimedTickCapacity = timedTicks,
            HashTickCapacity = hashTicks,
            ChecksStoreAccess = checksStoreAccess,
            CheckInterval = checkInterval,
        }.Build();
        Module = module;
    }

    internal CoreLoadModule Module { get; }

    internal World World { get; }

    /// <summary>The world after its fill ticks: the state the first tick of a measured pass starts from.</summary>
    internal World Filled()
    {
        for (var fill = 0; fill < Module.FillTicks; fill++)
        {
            World.Advance();
        }

        return World;
    }

    // The log before the stream it writes: its own thread ends once every line is in the stream.
    public void Dispose()
    {
        _ownJobs?.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }
}
