// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's schedule scenario, <c>engine:schedule-load</c>, and the pass it runs: a world of two hundred
/// systems that do nothing, so the pass measures what a world costs per system and nothing of a system's own
/// work. In a file of its own, as the other world scenarios are (EngineSuite.EntityLoad.cs).
/// </summary>
public sealed partial class EngineSuite
{
    private Profiler? _scheduleLoadProfiler;
    private MetricSampler? _scheduleLoadMetrics;
    private JsonLinesLog? _scheduleLoadLog;
    private World? _scheduleLoadWorld;

    /// <summary>
    /// The ticks the latest pass of <c>schedule-load</c> ran, warm-up and measured, counted by the zone its
    /// world opens around each of its systems, the engine's command step among them; none until it has run.
    /// </summary>
    public long ScheduleLoadTicksRun =>
        (_scheduleLoadProfiler?.ZonesClosed ?? 0) / (ScheduleLoadModule.Systems + 1);

    /// <summary>
    /// Whether the world of the latest pass of <c>schedule-load</c> checks its systems' store access;
    /// nothing until it has started. It does not, as <c>diag-load</c>'s does not.
    /// </summary>
    public bool? ScheduleLoadChecksStoreAccess => _scheduleLoadWorld?.ChecksStoreAccess;

    /// <summary>
    /// How many ticks apart the world of the latest pass of <c>schedule-load</c> checks its rules; nothing
    /// until it has started. Never, as <c>diag-load</c>'s does not.
    /// </summary>
    public int? ScheduleLoadCheckInterval => _scheduleLoadWorld?.CheckInterval;

    /// <summary>
    /// Whether the world of the latest pass of <c>schedule-load</c> hashes every store every tick; nothing
    /// until it has started. It does not, as <c>diag-load</c>'s does not.
    /// </summary>
    public bool? ScheduleLoadHashesEveryStoreEveryTick => _scheduleLoadWorld?.HashesEveryStoreEveryTick;

    // The scenario as the suite hands it over, as entity-load's is.
    private BenchmarkScenario ScheduleLoadScenario() =>
        new($"{Name}:schedule-load", ScheduleLoadWarmUpTicks, ScheduleLoadMeasuredTicks, ScheduleLoadBudget,
            StartScheduleLoad)
        {
            // What each of the two hundred systems took: this scenario is the world's per-system cost and
            // nothing else, so the systems are the whole of what it has to say.
            Systems = () => SystemTimesOf(_scheduleLoadWorld),
            StateHashes = () => StateHashesOf(_scheduleLoadWorld),
        };

    // A world of the engine's schedule-load module alone: two hundred systems that do nothing, so the pass
    // measures what the world costs per system - the log context, a zone, a clock reading and the tick's
    // metric sample - and nothing of a system's own work. It keeps the measured ticks' times, as diag-load's
    // does, so once the warm-up has rolled through the ring holds exactly the ticks the report judges. Its
    // zones are captured, as diag-load's are: the zone around each system is part of what it measures.
    private Action<long> StartScheduleLoad(TimeProvider time)
    {
        var profiler = new Profiler(time, RingCapacity) { Capturing = true };
        var metrics = new MetricSampler(RingCapacity);
        var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
        var world = new WorldBuilder([new ScheduleLoadModule()])
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = profiler,
            Jobs = _worldJobs,
            ChunkSize = JobsLoad.ScenarioChunkSize,
            MaximumLiveEntityIds = MaximumLiveEntityIds,
            TimedTickCapacity = ScheduleLoadMeasuredTicks,
            ChecksStoreAccess = ChecksStoreAccess,
            HashesEveryStoreEveryTick = HashesEveryStoreEveryTick,
        }.Build();

        // A pass of its own for every start, as diag-load has: the sampler holds its meters and the log its
        // thread until they are disposed, so the pass before this one goes now and the last one on dispose.
        _scheduleLoadMetrics?.Dispose();
        _scheduleLoadLog?.Dispose();
        _scheduleLoadProfiler = profiler;
        _scheduleLoadMetrics = metrics;
        _scheduleLoadLog = log;
        _scheduleLoadWorld = world;

        return _ => world.Advance();
    }
}
