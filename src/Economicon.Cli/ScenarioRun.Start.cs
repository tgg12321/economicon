// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.HotReload;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// How a run starts: the content its world reads, the world its modules build over that content, and the
/// files it records itself into, opened in the order a reader of the run folder expects them. A scenario
/// that cannot run - a pack that is not there, a world its modules cannot build, a claim over state it has
/// not - is refused here, before any tick.
/// </summary>
internal sealed partial class ScenarioRun
{
    /// <summary>
    /// Builds the world the scenario names and opens the run's files. Nothing has ticked when it returns.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// The world cannot be built from the modules the scenario named: a dependency one of them names is not
    /// among them, two share an ID, their constraints form a cycle, or one threw while it registered.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A claim of the scenario names state the world does not have (<see cref="ScenarioAssertions.Over"/>),
    /// or an order it scripts names a command type the world has not or carries bytes that are not that
    /// type's input (<see cref="ScriptedCommands.Over"/>).
    /// </exception>
    /// <exception cref="IOException">
    /// The run folder already holds a file of one of the run's names, or the save named by
    /// <paramref name="loadFrom"/> is not there to read.
    /// </exception>
    /// <exception cref="ByteFormatException">
    /// The save named by <paramref name="loadFrom"/> does not hold a save's bytes, or holds the state of
    /// another world than the one these modules build.
    /// </exception>
    public static ScenarioRun Start(
        ScenarioFile scenario, ModuleCatalog catalog, RunFolder folder, TimeProvider time, JobScheduler jobs,
        bool writesTrace, bool capturesHitches, bool keepsSnapshot = false,
        IReadOnlyList<StateQuery>? watches = null, long watchesFrom = 0, bool watchesPacks = false,
        string? loadFrom = null, long codeLoadNanoseconds = 0,
        ImmutableArray<FingerprintedCode> hashedCode = default)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(jobs);

        // Before any file is opened: a scenario naming a pack that is not there or holds a fault cannot run,
        // and the only thing its host is handed is the faults, not a half-written folder.
        // An omitted list is a run whose packs brought no code: `econ run` is the one way in that loads a
        // scenario's pack code at all (ScenarioCode), so every other caller has none to carry.
        ImmutableArray<FingerprintedCode> code = hashedCode.IsDefault ? [] : hashedCode;
        var modules = catalog.Build(scenario);
        var content = ScenarioContent.LoadedFor(scenario, modules, code, out var packs, out var fingerprint);
        return Opened(
            scenario, catalog, modules, content, packs, fingerprint, folder, time, jobs, writesTrace, capturesHitches,
            keepsSnapshot, watches, watchesFrom, watchesPacks, loadFrom, codeLoadNanoseconds);
    }

    // A save read into the world its own packs just built, before anything of the run has ticked. The read
    // answers with what the state needs and this content has not; where it answers with nothing missing the
    // restore follows at once, so a run either loads the whole save or leaves the world exactly as built.
    private static (LoadedSave? Loaded, MissingContent? Missing) TheSaveReadInto(World world, string? from)
    {
        if (from is null)
        {
            return (null, null);
        }

        using var file = File.OpenRead(from);
        var save = new SaveLoad(file, world, new SaveReadLimits());
        return save.ReadTheSave() is { } missing ? (null, missing) : (save.RestoreTheWorld(), null);
    }

    // The run's own files, its world and the writers over them, in the order a reader of the folder expects
    // them: everything here is undone again by the catch below if anything in it throws.
    private static ScenarioRun Opened(
        ScenarioFile scenario, ModuleCatalog catalog, IModule[] modules, ScenarioWorldContent content,
        ImmutableArray<OrderedPack> packs, ContentFingerprint fingerprint, RunFolder folder, TimeProvider time, JobScheduler jobs,
        bool writesTrace, bool capturesHitches, bool keepsSnapshot, IReadOnlyList<StateQuery>? watches,
        long watchesFrom, bool watchesPacks, string? loadFrom, long codeLoadNanoseconds)
    {
        var logFile = folder.CreateFile(RunFiles.Log);
        var log = new JsonLinesLog(logFile, world: 1, LogLevel.Information);
        var metrics = new MetricSampler(TheLatestTickAlone);
        var profiler = TheProfilerOf(time, jobs, writesTrace, capturesHitches);
        try
        {
            var builder = TheWorldBuilderOf(scenario, modules, content, time, jobs, log, metrics, profiler);
            var world = builder.Build();
            var (loaded, missing) = TheSaveReadInto(world, loadFrom);
            var claims = ScenarioAssertions.Over(scenario, world);
            var watching = RunWatches.Over(world, log, watches ?? [], watchesFrom, scenario.Settings.PageSize);
            var reloading = watchesPacks
                ? PackReloads.Over(world, log, scenario.Packs, modules, scenario.Settings.PageSize)
                : null;
            var scripted = ScriptedCommands.Over(scenario, world);
            var played = ThePlayedWorldOf(builder, world, modules, fingerprint, folder, scenario.Slots);
            try
            {
                if (loaded?.Session is { } session)
                {
                    played.Session.RestoreFrom(session);
                }

                return new ScenarioRun(
                    scenario, catalog, folder, time, writesTrace, capturesHitches, keepsSnapshot, jobs,
                    logFile, log, metrics, profiler, world, claims, watching, reloading, played, scripted,
                    codeLoadNanoseconds, fingerprint.Code)
                {
                    Packs = packs,
                    Fingerprint = fingerprint,
                    Loaded = loaded,
                    StartedAtTick = world.Tick,
                    MissingFromTheSave = missing,
                };
            }
            catch
            {
                played.Dispose();
                reloading?.Dispose();
                throw;
            }
        }
        catch
        {
            metrics.Dispose();
            log.Dispose();
            logFile.Dispose();
            throw;
        }
    }

    // The two files a run records what happened into, over the world its builder built. The replay names
    // what the builder was given and the modules the run loaded, in the order the scenario named them and at
    // the versions it loaded: a replay plays back only against those (design section 6).
    private static PlayedWorld ThePlayedWorldOf(
        WorldBuilder builder, World world, IModule[] modules, ContentFingerprint content, RunFolder folder,
        int slots)
    {
        var named = new ReplayModule[modules.Length];
        for (var order = 0; order < modules.Length; order++)
        {
            named[order] = new ReplayModule(modules[order].Id, modules[order].Version);
        }

        return PlayedWorld.Of(world, folder, slots, ReplayWorldInputs.Of(builder), named, content);
    }

    private static WorldBuilder TheWorldBuilderOf(
        ScenarioFile scenario, IModule[] modules, ScenarioWorldContent content, TimeProvider time,
        JobScheduler jobs,
        JsonLinesLog log, MetricSampler metrics, Profiler profiler) =>
        new WorldBuilder(modules)
        {
            Seed = scenario.Seed,
            Defs = content.Defs,
            Rules = content.Rules,
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = profiler,
            Jobs = jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = scenario.Settings.MaximumEntities,
            CheckInterval = scenario.Settings.CheckInterval,

            // Sized for every entity the scenario says its world may hold, in every archetype and in one
            // tick's commands: a tick that grows a table or a command buffer allocates, and a tick of a
            // simulation allocates nothing (.claude/rules/performance.md). A scenario that spawns none says
            // one entity and pays for one row.
            StartingEntityRows = scenario.Settings.MaximumEntities,
            StartingEntityCommands = scenario.Settings.MaximumEntities,
            TimedTickCapacity = TheLatestTickAlone,

            // The world hashes its stores at the scenario's checkpoints and nowhere else, which is what the
            // interval is for; the run's last tick is hashed by World.StateHashNow when it is not one.
            CheckpointInterval = scenario.Settings.CheckpointInterval,
            HashTickCapacity = TheLatestHashTickAlone,
        };
}
