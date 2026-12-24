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
/// A world of the idle game with whatever mod packs are laid over it, made the way a host makes one: the
/// packs read for content, each mod's module made from the code its pack carries, and the game's own module
/// beside them. Nothing here names a type of a mod - they are loaded as a player's game loads them.
/// </summary>
internal sealed class ModdedWorld : IDisposable
{
    private readonly MemoryStream _written = new();
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly JobScheduler _jobs;

    /// <summary>
    /// How many workshops the world may hold at once: room for every workshop the caps of the game's own
    /// content and of a data mod over it allow, standing at once, so a bot that buys for a whole run never
    /// runs the world out of entity rows.
    /// </summary>
    private const int Workshops = 1_024;

    internal ModdedWorld(string[] packFolders, int threads = 1)
    {
        using var packs = PackSet.Open([.. packFolders]);
        var code = LoadedCode.Of(packs);
        var brought = PackModules.Of(code);
        Assert.That(brought.Ok, Is.True, string.Join("; ", brought.Errors));
        IModule[] modules = [new IdleModule(), .. brought.Modules.Select(module => module.New())];
        var defTypes = ModuleDefTypes.Of(modules);
        var content = ContentLoad.Of(packs, defTypes, ModuleRuleValues.Of(modules));
        Assert.That(content.Database, Is.Not.Null, string.Join("; ", content.Errors));
        Defs = content.Database!;

        // Taken while the pack set is still open, as every fingerprint of a load is (ContentFingerprint.Of):
        // what this world's peer would claim at the start of a shared game.
        Fingerprint = ContentFingerprint.Of(
            content,
            packs,
            defTypes,
            [.. modules.Select(module => new FingerprintedModule(module.Id, module.Version))],
            code.Fingerprinted);

        _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 8, ticksPerSample: 1);
        _jobs = new JobScheduler(threads);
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

    internal DefDatabase Defs { get; }

    /// <summary>What this world was made with: the packs, the modules and the code those packs brought.</summary>
    internal ContentFingerprint Fingerprint { get; }

    /// <summary>How many commands the ticks this world has advanced refused in all.</summary>
    internal long Refusals { get; private set; }

    /// <summary>
    /// Advances the world, letting <paramref name="play"/> send the commands of each tick before it runs and
    /// <paramref name="watch"/> read the world after it: how a host hands a bot the game.
    /// </summary>
    internal void Advance(int ticks, Action play, Action watch)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            play();
            World.Advance();
            Refusals += World.RejectedCommandCount;
            watch();
        }
    }

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
        _written.Dispose();
    }
}
