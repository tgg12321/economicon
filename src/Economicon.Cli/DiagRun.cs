// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// One run of <c>econ diag</c>: its id and the three files it wrote, which is also what <c>--json</c> prints.
/// The files hold the tick and never the time, so two runs differ only in <c>trace.json</c>.
/// </summary>
internal sealed record DiagRun(string RunId, string Log, string Metrics, string Trace)
{
    // The built-in workload: a few ticks of the diag-load scenario, small enough to read and to open in Perfetto.
    private const int Ticks = 10;
    private const long World = 1;

    // What each thread may record: every zone of the built-in load's world and of the parallel load, should
    // one thread run all its chunks, and room for as many again as the world's from mods that take part.
    // Past that a thread keeps its latest zones and the trace loses its first ones.
    private const int ZoneCapacity = Ticks * ((2 * DiagModule.ZonesPerTick) + ParallelDiagLoad.ZonesPerTick);

    // What the run's log may write in a tick: the built-in load's lines and room for as many again from mods
    // that take part. A tick's lines past that are dropped, and the log says how many.
    private const int LogLinesPerTick = 2 * DiagModule.LinesPerTick;

    // Nothing in the run draws, so any seed does; a fixed one keeps two runs of the verb byte for byte equal.
    private const ulong Seed = 1;

    // Nothing in the run spawns, so the world holds the fewest IDs an allocator is built with.
    private const int MaximumLiveEntityIds = 1;

    // What a system that splits its work is handed for a chunk: the size the jobs-load scenario measured as
    // the fastest (work/m1-jobs/progress.md, T1). None of the built-in load's does; a mod's may.
    private const int ChunkSize = JobsLoad.ScenarioChunkSize;

    private const int RandomIdDigits = 6;

    /// <summary>
    /// Runs the workload, with <paramref name="mods"/> taking part in every tick as modules of the world and
    /// its parallel part on a job scheduler of <paramref name="jobThreads"/> threads, and writes its log,
    /// metrics and trace to a new folder in <paramref name="runsFolder"/>. The world's profiler is capturing,
    /// its metrics take a sample every tick and its log has a limit of lines a tick, which a mod's lines
    /// count against with every other's.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// A module cannot be loaded beside the engine's: a dependency it names is not here, two of them share an
    /// ID, their constraints form a cycle, or one threw while it registered.
    /// </exception>
    public static DiagRun Write(string runsFolder, TimeProvider time, int jobThreads, ReadOnlySpan<IModule> mods)
    {
        var id = NewId(time);
        var folder = Directory.CreateDirectory(Path.Combine(runsFolder, id)).FullName;
        var run = new DiagRun(
            id,
            Path.Combine(folder, "log.jsonl"),
            Path.Combine(folder, "metrics.json"),
            Path.Combine(folder, "trace.json"));

        using var scheduler = new JobScheduler(jobThreads);
        var profiler = new Profiler(time, ZoneCapacity, jobThreads) { Capturing = true };
        var parallelLoad = new ParallelDiagLoad(profiler, scheduler, jobThreads);
        using var metrics = new MetricSampler(capacity: Ticks);
        using (var logFile = CreateFile(run.Log))
        {
            // Disposed before its file is closed: every line is in the file by then, and the log's thread has ended.
            using var log = new JsonLinesLog(logFile, World, LogLevel.Information, LogLinesPerTick);

            // The modules may be handed in any order: the world registers them in dependency order and runs
            // their systems in the one order their phases and constraints give. The world sets each line's
            // tick and system, times every system and closes the tick's metric samples, so what a mod records
            // in a tick is in that tick's sample.
            var world = new WorldBuilder([.. mods, new DiagModule()])
            {
                Seed = new WorldSeed(Seed),
                Time = time,
                Log = log,
                Metrics = metrics,
                Profiler = profiler,
                Jobs = scheduler,
                ChunkSize = ChunkSize,
                MaximumLiveEntityIds = MaximumLiveEntityIds,
                TimedTickCapacity = Ticks,
            }.Build();
            for (var tick = 0; tick < Ticks; tick++)
            {
                world.Advance();

                // Beside the world and after its tick, on the scheduler the world's systems are handed: the
                // parallel load makes every thread meet for the trace's sake, which is no system's work.
                parallelLoad.RunTick();
            }
        }

        using var metricsFile = CreateFile(run.Metrics);
        MetricJson.Write(metrics, metricsFile);
        using var traceFile = CreateFile(run.Trace);
        ChromeTrace.Write(profiler, traceFile);
        return run;
    }

    // The second it started, so run folders sort by time, and random digits, so runs started in the same
    // second, by this process or another, get folders of their own with nothing to coordinate.
    private static string NewId(TimeProvider time)
    {
        var started = time.GetUtcNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return $"{started}-{RandomNumberGenerator.GetHexString(RandomIdDigits, lowercase: true)}";
    }

    // CreateNew: a run never writes over another run's file, whatever the id.
    private static FileStream CreateFile(string path) => new(path, FileMode.CreateNew, FileAccess.Write);
}
