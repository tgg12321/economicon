// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Mods;
using Economicon.Sim;
using IdleGame;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A world of the idle game with the mod's built pack over it, made the way a host makes one: the two packs
/// read for content, the mod's module made from the code its pack carries, and the game's own module beside
/// it. Nothing here names a type of the mod - it is loaded as a player's game loads it.
/// </summary>
internal sealed class ModdedWorld : IDisposable
{
    private readonly MemoryStream _written = new();
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly JobScheduler _jobs;

    /// <summary>
    /// How many workshops the world may hold at once. The game's own content founds a handful and this world
    /// buys none, so this is room to spare rather than a number the game reaches.
    /// </summary>
    private const int Workshops = 512;

    internal ModdedWorld(string gamesPack, string modsPack)
    {
        using var packs = PackSet.Open([gamesPack, modsPack]);
        var brought = PackModules.Of(LoadedCode.Of(packs));
        Assert.That(brought.Ok, Is.True, string.Join("; ", brought.Errors));
        IModule[] modules = [new IdleModule(), .. brought.Modules.Select(module => module.New())];
        var content = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules));
        Assert.That(content.Database, Is.Not.Null, string.Join("; ", content.Errors));

        _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 8, ticksPerSample: 1);
        _jobs = new JobScheduler(threadCount: 1);
        World = new WorldBuilder(modules)
        {
            Seed = new WorldSeed(20_261_223),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 8),
            Jobs = _jobs,
            Defs = content.Database,
            Rules = content.Rules,
            ChunkSize = 16,

            // Room for every workshop the game's own content founds, with the entity rows and the one
            // tick's commands sized for that many up front: a tick that grows either of them allocates, and
            // a warmed tick of a simulation allocates nothing (.claude/rules/performance.md).
            MaximumLiveEntityIds = Workshops,
            StartingEntityRows = Workshops,
            StartingEntityCommands = Workshops,
            CheckInterval = 1,
            TimedTickCapacity = 8,
        }.Build();
    }

    internal World World { get; }

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
        _written.Dispose();
    }
}
