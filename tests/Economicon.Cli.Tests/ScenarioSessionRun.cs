// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Net;
using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli.Tests;

/// <summary>
/// A scenario's world and the session that plays it, as a game's host holds them: one world of the modules
/// the file names at its seed, one session over its player slots, and the file's scripted orders submitted
/// again every time its ticks come round, so a run of any length has orders in every stretch of it. A run
/// hands its state to another run as a snapshot or as save bytes, which is what a loaded game is.
/// </summary>
internal sealed class ScenarioSessionRun : IDisposable
{
    private readonly ScenarioFile _scenario;
    private readonly JobScheduler _jobs;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly StandingClock _time = new();

    private ScenarioSessionRun(ScenarioFile scenario, ModuleCatalog catalog, int threads, int hashTickCapacity)
    {
        _scenario = scenario;
        _jobs = new JobScheduler(threads);

        // To nowhere, as every scenario's log goes when the run is not the owner's: a refused order costs the
        // tick its line and not a disk.
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 8);
        Modules = catalog.Build(scenario);
        World = new WorldBuilder(Modules)
        {
            Seed = scenario.Seed,
            Time = _time,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(_time, capacity: 8),
            Jobs = _jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = scenario.Settings.MaximumEntities,
            StartingEntityRows = scenario.Settings.MaximumEntities,
            StartingEntityCommands = scenario.Settings.MaximumEntities,
            TimedTickCapacity = 8,
            CheckpointInterval = scenario.Settings.CheckpointInterval,
            HashTickCapacity = hashTickCapacity,
        }.Build();
        var network = new LoopbackNetwork(
            OnePlayerSession.PeerCount,
            PlaySessionBuilder.DefaultMessageByteLimit,
            LoopbackNetwork.DefaultInboxByteCapacity);
        Session = new PlaySessionBuilder(World, network.PeerAt(0))
        {
            SlotCount = scenario.Slots,
            TurnDelay = TurnDelay,
            CommandTypes = OnePlayerSession.CommandTypesOf(World),
        }.Build();
    }

    /// <summary>
    /// How many ticks ahead an order is submitted for, two so that a save taken between ticks is taken while
    /// the session already holds a turn for a tick it has not reached (work/m2-saves/goal.md, Continuing a
    /// loaded world).
    /// </summary>
    internal const int TurnDelay = 2;

    /// <summary>The elements one chunk of a tick's split work holds, as <c>econ run</c> gives a scenario.</summary>
    private const int ChunkSize = 1024;

    internal World World { get; }

    internal PlaySession Session { get; }

    internal IReadOnlyList<IModule> Modules { get; }

    internal static ScenarioSessionRun Of(
        ScenarioFile scenario, ModuleCatalog catalog, int threads, int hashTickCapacity) =>
        new(scenario, catalog, threads, hashTickCapacity);

    /// <summary>
    /// Plays ticks until the world has run <paramref name="tick"/> of them, submitting the scenario's orders
    /// before each tick closes as <c>econ run</c> does.
    /// </summary>
    internal void AdvanceTo(long tick)
    {
        while (World.Tick < tick)
        {
            SubmitTheOrdersAfter(World.Tick);
            OnePlayerSession.PlayOneTick(Session);
        }
    }

    /// <summary>
    /// Submits the scenario's first order <paramref name="count"/> times over, so the next tick closes with
    /// far more orders received than a scenario of its own scripts: what a session of a busy game holds for
    /// the ticks to come, and what a save taken then carries.
    /// </summary>
    internal void SubmitTheFirstOrderOver(int count)
    {
        var command = _scenario.Commands[0];
        for (var at = 0; at < count; at++)
        {
            Session.Submit(command.Slot, command.Type, command.Payload);
        }
    }

    /// <summary>
    /// The state of this run as a save holds it, with the session's own state beside the world's.
    /// </summary>
    internal SaveContents StateToSave() => new()
    {
        Snapshot = WorldSnapshot.Of(World),
        Modules = SavedModulesOf(World),
        Stores = SavedStoreVersion.AllOf(World),
        Session = Session.StateToSave(),
    };

    /// <summary>Takes over the world and the session state of a save, as loading a saved game does.</summary>
    internal void RestoreFrom(SaveContents saved)
    {
        ArgumentNullException.ThrowIfNull(saved);

        saved.Snapshot.RestoreInto(World);
        Session.RestoreFrom(saved.Session!);
    }

    /// <summary>The hash trail the world left after <paramref name="tick"/>, a line a store a tick.</summary>
    internal string[] TrailAfter(long tick)
    {
        var after = new List<string>(World.HashTrail.Count);
        for (var i = 0; i < World.HashTrail.Count; i++)
        {
            var (hashed, store, hash) = World.HashTrail[i];
            if (hashed > tick)
            {
                after.Add(string.Create(
                    System.Globalization.CultureInfo.InvariantCulture, $"tick {hashed} {store} {hash:x16}"));
            }
        }

        return [.. after];
    }

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }

    /// <summary>The modules of a world as a save's module list names them, by id and version.</summary>
    internal static SavedModule[] SavedModulesOf(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        var modules = new SavedModule[world.ModuleCount];
        for (var i = 0; i < modules.Length; i++)
        {
            modules[i] = new SavedModule(world.ModuleIdAt(i), world.ModuleVersionAt(i));
        }

        return modules;
    }

    // The orders the scenario scripts after this tick, its script running again every time its own ticks come
    // round: the file scripts a handful of ticks and a continuation run is hundreds of them, so without the
    // cycle the stretch under test would have no orders in it at all.
    private void SubmitTheOrdersAfter(long tick)
    {
        var inTheCycle = (int)(tick % _scenario.Ticks);
        for (var order = 0; order < _scenario.Commands.Count; order++)
        {
            var command = _scenario.Commands[order];
            if (command.AfterTick == inTheCycle)
            {
                Session.Submit(command.Slot, command.Type, command.Payload);
            }
        }
    }
}
