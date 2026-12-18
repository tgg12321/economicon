// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Microsoft.Extensions.Logging;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a host hands a world, made once for a test: the world's seed, a clock that stands still, a log over a
/// stream the test reads back, a metric sampler, a profiler, and the job scheduler and chunk size its systems
/// split their work with. Tests build their worlds through this, so what every world is given is stated in
/// one place and is disposed with the test.
/// </summary>
internal sealed class WorldHost : IDisposable
{
    /// <summary>The entity-ID bound every world a test builds is given.</summary>
    internal const int MaximumLiveEntityIds = 64;

    private readonly MemoryStream _written = new();
    private readonly int _timedTicks;
    private readonly bool _checksStoreAccess;
    private readonly int _checkpointInterval;
    private readonly int _storeHashInterval;
    private readonly bool _hashesEveryStoreEveryTick;
    private readonly int _hashTicks;
    private readonly int _chunkSize;
    private readonly int _startingEntityRows;
    private readonly int _startingEntityCommands;
    private readonly int _commands;
    private readonly int _commandPayloadBytes;
    private readonly int _commandPayloadByteLimit;
    private readonly int _eventCapacity;
    private readonly int _watchedChanges;
    private readonly int? _checkInterval;

    // The host's own scheduler; none when the test handed in a pool several worlds share, which stays the
    // test's to dispose.
    private readonly JobScheduler? _ownJobs;

    // The clock the world times its systems by: the standing-still one above, unless a test that measures
    // what a system took asked for a real one.
    private readonly TimeProvider _clock;

    internal WorldHost(
        ulong seed = 20_261_209, int timedTicks = 8, long clockStep = 0, bool checksStoreAccess = true,
        int checkpointInterval = 1, int storeHashInterval = 1, bool hashesEveryStoreEveryTick = true,
        int hashTicks = 128, int threads = 1, int chunkSize = 16, int ticksPerSample = 1,
        JobScheduler? sharedJobs = null, int? logLinesPerTick = null, int startingEntityRows = 16,
        int startingEntityCommands = 16, int commands = 64, int commandPayloadBytes = 1024,
        int commandPayloadByteLimit = 64, int eventCapacity = 64, bool realClock = false,
        int watchedChanges = 256, int? checkInterval = null)
    {
        _watchedChanges = watchedChanges;
        _eventCapacity = eventCapacity;
        _checkInterval = checkInterval;
        _commands = commands;
        _commandPayloadBytes = commandPayloadBytes;
        _commandPayloadByteLimit = commandPayloadByteLimit;
        Seed = new WorldSeed(seed);
        Time = new FakeTime { Step = clockStep };
        _clock = realClock ? TimeProvider.System : Time;
        Log = logLinesPerTick is { } limit
            ? new JsonLinesLog(_written, world: 1, LogLevel.Information, limit)
            : new JsonLinesLog(_written, world: 1, LogLevel.Information);

        // Capturing, so a test reads the zones its world opened: a profiler records none until its host
        // switches a capture on.
        Profiler = new Profiler(Time, capacity: 64) { Capturing = true };
        _timedTicks = timedTicks;
        _checksStoreAccess = checksStoreAccess;
        _checkpointInterval = checkpointInterval;
        _storeHashInterval = storeHashInterval;
        _hashesEveryStoreEveryTick = hashesEveryStoreEveryTick;
        _hashTicks = hashTicks;
        _chunkSize = chunkSize;
        _startingEntityRows = startingEntityRows;
        _startingEntityCommands = startingEntityCommands;
        _ownJobs = sharedJobs is null ? new JobScheduler(threads) : null;
        Jobs = sharedJobs ?? _ownJobs!;
        Metrics = new MetricSampler(capacity: 8, ticksPerSample);
    }

    internal WorldSeed Seed { get; }

    internal FakeTime Time { get; }

    internal JsonLinesLog Log { get; }

    internal MetricSampler Metrics { get; }

    internal Profiler Profiler { get; }

    internal JobScheduler Jobs { get; }

    /// <summary>The defs the host hands its worlds: none unless the test loaded a pack.</summary>
    internal DefDatabase Defs { get; init; } = DefDatabase.None();

    /// <summary>The rules the host hands its worlds: none unless the test loaded a pack that carries some.</summary>
    internal CompiledRules Rules { get; init; } = CompiledRules.None();

    /// <summary>A builder of a world with these things, for a test that wants to watch the build itself.</summary>
    internal WorldBuilder Builder(IReadOnlyList<IModule> modules) =>
        new(modules)
        {
            Seed = Seed,
            Time = _clock,
            Log = Log,
            Metrics = Metrics,
            Profiler = Profiler,
            Jobs = Jobs,
            Defs = Defs,
            Rules = Rules,
            ChunkSize = _chunkSize,
            MaximumLiveEntityIds = MaximumLiveEntityIds,
            TimedTickCapacity = _timedTicks,
            ChecksStoreAccess = _checksStoreAccess,
            CheckpointInterval = _checkpointInterval,
            StoreHashInterval = _storeHashInterval,
            HashesEveryStoreEveryTick = _hashesEveryStoreEveryTick,
            HashTickCapacity = _hashTicks,
            StartingEntityRows = _startingEntityRows,
            StartingEntityCommands = _startingEntityCommands,
            CommandCapacity = _commands,
            CommandPayloadByteCapacity = _commandPayloadBytes,
            CommandPayloadByteLimit = _commandPayloadByteLimit,
            EventCapacity = _eventCapacity,
            WatchedChangeCapacity = _watchedChanges,
            CheckInterval = _checkInterval,
        };

    internal World Build(IReadOnlyList<IModule> modules) => Builder(modules).Build();

    /// <summary>
    /// A builder the host named no hash settings to, for a test of what a world hashes when its host leaves
    /// that to the engine.
    /// </summary>
    internal WorldBuilder BuilderNamingNoHashSettings(IReadOnlyList<IModule> modules) =>
        new(modules)
        {
            Seed = Seed,
            Time = Time,
            Log = Log,
            Metrics = Metrics,
            Profiler = Profiler,
            Jobs = Jobs,
            ChunkSize = 1,
            MaximumLiveEntityIds = MaximumLiveEntityIds,
            TimedTickCapacity = 1,
        };

    /// <summary>The log lines written so far, one JSON string per line.</summary>
    internal string[] Lines()
    {
        Log.Flush();
        return Encoding.UTF8.GetString(_written.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    // The log before the stream it writes: its own thread ends once every line is in the stream.
    public void Dispose()
    {
        _ownJobs?.Dispose();
        Metrics.Dispose();
        Log.Dispose();
        _written.Dispose();
    }
}
