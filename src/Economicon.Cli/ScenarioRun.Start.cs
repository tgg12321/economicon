// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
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
    /// <exception cref="IOException">The run folder already holds a file of one of the run's names.</exception>
    public static ScenarioRun Start(
        ScenarioFile scenario, IModule[] modules, RunFolder folder, TimeProvider time, JobScheduler jobs,
        bool writesTrace, bool capturesHitches)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(jobs);

        // Before any file is opened: a scenario naming a pack that is not there or holds a fault cannot run,
        // and the only thing its host is handed is the faults, not a half-written folder.
        var defs = ScenarioContent.LoadedFor(scenario, modules);
        return Opened(scenario, modules, defs, folder, time, jobs, writesTrace, capturesHitches);
    }

    // The run's own files, its world and the writers over them, in the order a reader of the folder expects
    // them: everything here is undone again by the catch below if anything in it throws.
    private static ScenarioRun Opened(
        ScenarioFile scenario, IModule[] modules, DefDatabase defs, RunFolder folder, TimeProvider time,
        JobScheduler jobs, bool writesTrace, bool capturesHitches)
    {
        var logFile = folder.CreateFile(RunFiles.Log);
        var log = new JsonLinesLog(logFile, world: 1, LogLevel.Information);
        var metrics = new MetricSampler(TheLatestTickAlone);
        var profiler = TheProfilerOf(time, jobs, writesTrace, capturesHitches);
        try
        {
            // The world before the report: a scenario whose modules cannot build a world never had a report
            // to write, and the folder holds its log alone. The builder is kept: the replay records it.
            var builder = TheWorldBuilderOf(scenario, modules, defs, time, jobs, log, metrics, profiler);
            var world = builder.Build();

            // Before the report: a scenario claiming state the world has not is a scenario that cannot run,
            // and its folder holds its log alone, as one whose modules cannot build a world does.
            var claims = ScenarioAssertions.Over(scenario, world);

            // Before the report, as the claims are: an order the world cannot take is wrong with the
            // scenario file, and the folder it leaves holds its log alone.
            var scripted = ScriptedCommands.Over(scenario, world);

            // After the world, because the log's header names the command types the world's modules
            // registered, and before the report, which says the run left these files.
            var played = ThePlayedWorldOf(builder, world, modules, folder, scenario.Slots);
            try
            {
                return new ScenarioRun(
                    scenario, folder, time, writesTrace, capturesHitches, jobs.ThreadCount, logFile, log,
                    metrics, profiler, world, claims, played, scripted);
            }
            catch
            {
                played.Dispose();
                throw;
            }
        }
        catch
        {
            // Whatever the modules did, the files this run had opened are closed: a host that is told the
            // scenario cannot run holds none of them. The log before the stream it writes.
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
        WorldBuilder builder, World world, IModule[] modules, RunFolder folder, int slots)
    {
        var named = new ReplayModule[modules.Length];
        for (var order = 0; order < modules.Length; order++)
        {
            named[order] = new ReplayModule(modules[order].Id, modules[order].Version);
        }

        return PlayedWorld.Of(world, folder, slots, ReplayWorldInputs.Of(builder), named);
    }

    private static WorldBuilder TheWorldBuilderOf(
        ScenarioFile scenario, IModule[] modules, DefDatabase defs, TimeProvider time, JobScheduler jobs,
        JsonLinesLog log, MetricSampler metrics, Profiler profiler) =>
        new WorldBuilder(modules)
        {
            Seed = scenario.Seed,
            Defs = defs,
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = profiler,
            Jobs = jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = scenario.Settings.MaximumEntities,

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
