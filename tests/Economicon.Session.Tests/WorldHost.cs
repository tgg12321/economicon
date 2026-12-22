// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Session.Tests;

/// <summary>
/// What a host hands a world, made once for a test: its seed, a clock that stands still, a log nothing reads,
/// a metric sampler, a profiler, and the job scheduler and chunk size its systems split their work with.
/// Tests build their worlds through this, so what every world is given is stated in one place, and two worlds
/// built from one host are the same world twice.
/// </summary>
internal sealed class WorldHost : IDisposable
{
    private readonly JobScheduler _jobs;
    private readonly JsonLinesLog _log = new(Stream.Null, world: 1, LogLevel.Information);
    private readonly MetricSampler _metrics = new(capacity: 8);
    private readonly Profiler _profiler;

    /// <summary>
    /// A host whose worlds hand their chunks to <paramref name="threads"/> workers: one, unless a test asks
    /// for more to see that a tick's result does not depend on how many there are.
    /// </summary>
    /// <param name="threads">How many workers the job scheduler runs.</param>
    internal WorldHost(int threads = 1)
    {
        _jobs = new JobScheduler(threads);
        _profiler = new Profiler(new StillClock(), capacity: 8);
    }

    /// <summary>
    /// How many ticks apart the worlds of this host record every store's hash, tick 0 first: 1, every tick,
    /// unless a test builds its host with another interval to see what happens between two checkpoints.
    /// </summary>
    internal int CheckpointInterval { get; init; } = 1;

    /// <summary>
    /// The pool whose threads the worlds of this host hand their chunks to: what an allocation test reads the
    /// bytes of the threads beside the tick's own from (<c>WorkerBytes</c>).
    /// </summary>
    internal JobScheduler Jobs => _jobs;

    /// <summary>A world of <paramref name="modules"/> with everything this host hands one.</summary>
    internal World Build(params IReadOnlyList<IModule> modules) =>
        new WorldBuilder(modules)
        {
            Seed = new WorldSeed(20_261_210),
            Time = new StillClock(),
            Log = _log,
            Metrics = _metrics,
            Profiler = _profiler,
            Jobs = _jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = 16,
            TimedTickCapacity = 1,
            CheckpointInterval = CheckpointInterval,
            HashTickCapacity = 64,
        }.Build();

    public void Dispose()
    {
        _metrics.Dispose();
        _log.Dispose();
        _jobs.Dispose();
    }

    // A clock that never moves: a world's own timings are not what these tests measure.
    private sealed class StillClock : TimeProvider
    {
        public override long GetTimestamp() => 0;
    }
}
