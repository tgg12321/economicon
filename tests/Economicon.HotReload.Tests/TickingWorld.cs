// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;

using Microsoft.Extensions.Logging;

namespace Economicon.HotReload.Tests;

/// <summary>
/// The smallest real world a test can advance, so the proof that preparing a reload candidate stays off the
/// tick loop uses the engine's own tick rather than a stand-in counter.
/// </summary>
internal sealed class TickingWorld : IDisposable
{
    private readonly JobScheduler _jobs = new(threadCount: 1);
    private readonly JsonLinesLog _log = new(Stream.Null, world: 1, LogLevel.Information);
    private readonly MetricSampler _metrics = new(capacity: 4);

    public TickingWorld(params IModule[] modules)
        : this(DefDatabase.None(), CompiledRules.None(), modules)
    {
    }

    /// <summary>A world on content a host loaded, which is what a reload of that content swaps.</summary>
    public TickingWorld(DefDatabase defs, CompiledRules rules, params IModule[] modules) =>
        World = new WorldBuilder(modules)
        {
            Defs = defs,
            Rules = rules,
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 4),
            Jobs = _jobs,
            ChunkSize = 64,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 1,
        }.Build();

    public World World { get; }

    public void Dispose()
    {
        _jobs.Dispose();
        _log.Dispose();
    }
}
