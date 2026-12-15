// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A world of the engine's diag module alone, for a test that drives the load itself rather than through
/// <c>econ diag</c>. The verb builds its own (DiagRun) and the benchmark suite another; what they share is the
/// module, so this says only what a host has to hand a world.
/// </summary>
internal static class DiagWorld
{
    /// <summary>The systems the diag module registers.</summary>
    internal const int Systems = 10;

    /// <summary>
    /// The engine's own step that applies a tick's commands: the first system of every world, the load's
    /// included.
    /// </summary>
    internal const string CommandStep = "engine:apply-commands";

    /// <summary>
    /// The zones one tick of the world closes: the load's hundred steps for each of its ten systems, inside
    /// the zone the world opens around each system, and the zone around the engine's command step.
    /// </summary>
    internal const int ZonesPerTick = (Systems * 100) + Systems + 1;

    /// <summary>The steps of one system, each of which is one zone of the load's own.</summary>
    internal const int StepsPerSystem = 100;

    /// <summary>
    /// The metric series every world's engine registers for its commands and its sim events, last because
    /// they are made once every module has registered its own.
    /// </summary>
    internal static readonly string[] EngineSeries =
        ["engine:commands.applied", "engine:commands.rejected", "engine:events.published"];

    // Nothing in the load draws, so any seed does; a fixed one keeps two runs of the verb byte for byte equal.
    private const ulong Seed = 1;

    // Nothing in the load spawns, so the world holds the fewest IDs an allocator is built with.
    private const int MaximumLiveEntityIds = 1;

    /// <summary>The ID of the diag module: what a mod names to depend on it.</summary>
    internal static NamespacedId Module { get; } = new DiagModule().Id;

    internal static World Of(
        TimeProvider time, Profiler profiler, MetricSampler metrics, JsonLinesLog log, int timedTicks = 1) =>
        Of([new DiagModule()], time, profiler, metrics, log, timedTicks);

    /// <summary>
    /// A world of <paramref name="modules"/> with the same seed, entity bound and clock the verb's world has,
    /// for a test that adds a mod's module beside the engine's. <paramref name="checkpointInterval"/> says how
    /// many ticks apart its stores are hashed, for a test that holds the world to a hash trail, and
    /// <paramref name="checkInterval"/> how many ticks apart its invariants are checked, none when it is 0.
    /// </summary>
    internal static World Of(
        IReadOnlyList<IModule> modules,
        TimeProvider time,
        Profiler profiler,
        MetricSampler metrics,
        JsonLinesLog log,
        int timedTicks = 1,
        int checkpointInterval = int.MaxValue,
        int checkInterval = 0) =>
        BuilderOf(modules, time, profiler, metrics, log, timedTicks, checkpointInterval, checkInterval).Build();

    /// <summary>
    /// The same world as a builder that has not built it yet, for a test that records a replay of it: what a
    /// replay says of the world it was recorded from is read from the builder.
    /// </summary>
    internal static WorldBuilder BuilderOf(
        IReadOnlyList<IModule> modules,
        TimeProvider time,
        Profiler profiler,
        MetricSampler metrics,
        JsonLinesLog log,
        int timedTicks = 1,
        int checkpointInterval = int.MaxValue,
        int checkInterval = 0) =>
        new WorldBuilder(modules)
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = profiler,

            // No system of this world splits its work: a scheduler of the calling thread alone makes no
            // thread, so nothing is left to dispose.
            Jobs = new JobScheduler(threadCount: 1),
            ChunkSize = 1,
            MaximumLiveEntityIds = MaximumLiveEntityIds,
            TimedTickCapacity = timedTicks,
            CheckpointInterval = checkpointInterval,
            HashTickCapacity = 1,
            CheckInterval = checkInterval,
        };
}
