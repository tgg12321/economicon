// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ run &lt;scenario&gt;</c>: reads the scenario file, builds its world from the modules the
/// catalog has for the ones it names, and runs its ticks. <see cref="Program"/> dispatches to it.
/// </summary>
internal static class RunCommand
{
    // Nothing in a run reads the world's instruments yet, so the world is built with the least of each it can
    // hold: T2 gives the run its folder, with the log, the metrics summary and the report written from them.
    private const int InstrumentCapacity = 1;

    // No scenario spawns entities yet, which needs m1-entities; the world holds the fewest IDs an allocator
    // is built with until a scenario can ask for more.
    private const int MaximumLiveEntityIds = 1;

    // What a system that splits its work is handed for a chunk: the size the jobs-load scenario measured as
    // the fastest (work/m1-jobs/progress.md, T1), as diag hands its world. It is part of what a run computes.
    private const int ChunkSize = JobsLoad.ScenarioChunkSize;

    internal static int Run(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog)
    {
        if (options is not [var path] || path.StartsWith('-'))
        {
            error.WriteLine($"Usage: econ run <scenario>. Got: econ run {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        ScenarioFile scenario;
        IModule[] modules;
        try
        {
            scenario = ScenarioFile.ReadFrom(path);
            modules = catalog.Build(scenario);
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }

        return RunTheScenario(scenario, modules, output, error, time);
    }

    private static int RunTheScenario(
        ScenarioFile scenario, IModule[] modules, TextWriter output, TextWriter error, TimeProvider time)
    {
        using var jobs = new JobScheduler(JobThreads.Default);
        using var metrics = new MetricSampler(InstrumentCapacity);
        var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        World world;

        // A world that cannot be built from the modules the scenario named is a scenario that cannot run: the
        // modules are its own, so what is wrong with them is wrong with the file.
        try
        {
            world = new WorldBuilder(modules)
            {
                Seed = scenario.Seed,
                Time = time,
                Log = log,
                Metrics = metrics,
                Profiler = new Profiler(time, InstrumentCapacity, JobThreads.Default),
                Jobs = jobs,
                ChunkSize = ChunkSize,
                MaximumLiveEntityIds = MaximumLiveEntityIds,
                TimedTickCapacity = InstrumentCapacity,
            }.Build();
        }
        catch (WorldLoadException cannotLoad)
        {
            error.WriteLine($"Cannot run '{scenario.Path}': {cannotLoad.Message}");
            return ExitCode.UsageError;
        }

        for (var tick = 0; tick < scenario.Ticks; tick++)
        {
            world.Advance();
        }

        output.WriteLine(FormattableString.Invariant(
            $"Ran '{scenario.Name}': {scenario.Ticks} ticks of {world.SystemCount} systems, seed {scenario.Seed.Value}."));
        return ExitCode.Ok;
    }
}
