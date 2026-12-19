// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What a host hands a world, made once for a test: its seed, a clock that stands still, a log, a metric
/// sampler, a profiler and the job scheduler its systems split their work with. The snapshot tests build
/// their worlds through this, so what every world is given is stated in one place.
/// </summary>
internal sealed class SnapshotHost : IDisposable
{
    /// <summary>The entity-ID bound a world a snapshot test builds is given unless it asks for another.</summary>
    internal const int MaximumLiveEntityIds = 32;

    /// <summary>The most payload bytes a command of these worlds carries.</summary>
    internal const int CommandPayloadByteLimit = 64;

    private readonly MemoryStream _written = new();
    private readonly JobScheduler _jobs;
    private readonly int _checkpointInterval;
    private readonly int _storeHashInterval;
    private readonly bool _hashesEveryStoreEveryTick;
    private readonly ulong _seed;
    private readonly int _hashTickCapacity;
    private readonly int _eventCapacity;
    private readonly int _maximumLiveEntityIds;
    private readonly bool _checksStoreAccess;
    private readonly DefDatabase _defs;

    internal SnapshotHost(
        int threads = 1,
        int checkpointInterval = 1,
        int storeHashInterval = 1,
        bool hashesEveryStoreEveryTick = true,
        ulong seed = 20_261_210,
        int hashTickCapacity = 64,
        int eventCapacity = 64,
        int maximumLiveEntityIds = MaximumLiveEntityIds,
        bool checksStoreAccess = true,
        DefDatabase? defs = null)
    {
        _defs = defs ?? DefDatabase.None();
        _jobs = new JobScheduler(threads);
        Workers = new WorkerBytes(_jobs, threads);
        _checkpointInterval = checkpointInterval;
        _storeHashInterval = storeHashInterval;
        _hashesEveryStoreEveryTick = hashesEveryStoreEveryTick;
        _seed = seed;
        _hashTickCapacity = hashTickCapacity;
        _eventCapacity = eventCapacity;
        _maximumLiveEntityIds = maximumLiveEntityIds;
        _checksStoreAccess = checksStoreAccess;
        Time = new StandingClock();
        Log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
        Metrics = new MetricSampler(capacity: 8);
        Profiler = new Profiler(Time, capacity: 64);
    }

    internal TimeProvider Time { get; }

    /// <summary>The bytes the pool's worker threads have allocated, for an allocation test of a tick.</summary>
    internal WorkerBytes Workers { get; }

    internal JsonLinesLog Log { get; }

    internal MetricSampler Metrics { get; }

    internal Profiler Profiler { get; }

    /// <summary>The thread pool a test hands a playback of a replay, which brings its own host services.</summary>
    internal JobScheduler Jobs => _jobs;

    internal World Build(params IReadOnlyList<IModule> modules) => Builder(modules).Build();

    /// <summary>
    /// What the world is built from, for a test that records the inputs of the run as well as running it.
    /// </summary>
    internal WorldBuilder Builder(params IReadOnlyList<IModule> modules) =>
        new WorldBuilder(modules)
        {
            Seed = new WorldSeed(_seed),
            Time = Time,
            Log = Log,
            Metrics = Metrics,
            Profiler = Profiler,
            Jobs = _jobs,
            ChunkSize = 16,
            Defs = _defs,
            MaximumLiveEntityIds = _maximumLiveEntityIds,
            TimedTickCapacity = 8,
            CheckpointInterval = _checkpointInterval,
            StoreHashInterval = _storeHashInterval,
            HashesEveryStoreEveryTick = _hashesEveryStoreEveryTick,
            HashTickCapacity = _hashTickCapacity,
            EventCapacity = _eventCapacity,
            CommandCapacity = 32,
            CommandPayloadByteCapacity = 1024,
            CommandPayloadByteLimit = CommandPayloadByteLimit,
            ChecksStoreAccess = _checksStoreAccess,
        };

    public void Dispose()
    {
        _jobs.Dispose();
        Metrics.Dispose();
        Log.Dispose();
        _written.Dispose();
    }
}
