// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using Economicon.Core;
using Economicon.Core.Jobs;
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

    // What each thread may record: every zone of the built-in load and of the parallel load, should one
    // thread run all its chunks, and room for as many again as the built-in load's from mods that take part.
    // Past that a thread keeps its latest zones and the trace loses its first ones.
    private const int ZoneCapacity = Ticks * ((2 * DiagLoad.ZonesPerTick) + ParallelDiagLoad.ZonesPerTick);

    // What the run's log may write in a tick: the built-in load's lines and room for as many again from mods
    // that take part. A tick's lines past that are dropped, and the log says how many.
    private const int LogLinesPerTick = 2 * DiagLoad.LinesPerTick;

    private const int RandomIdDigits = 6;

    /// <summary>
    /// Runs the workload, with <paramref name="mods"/> taking part in every tick and its parallel part on a
    /// job scheduler of <paramref name="jobThreads"/> threads, and writes its log, metrics and trace to a new
    /// folder in <paramref name="runsFolder"/>.
    /// </summary>
    public static DiagRun Write(
        string runsFolder, TimeProvider time, int jobThreads, ReadOnlySpan<DiagWorkload> mods)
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

            // The built-in load is last: its tick closes the tick's metric samples, so what a mod records in
            // a tick is in that tick's sample.
            DiagWorkload[] workloads = [.. mods, StartDiagLoad];
            var started = Array.ConvertAll(workloads, start => start(profiler, metrics, log));
            for (var tick = 0; tick < Ticks; tick++)
            {
                log.Tick = tick;
                foreach (var runTick in started)
                {
                    // Until a workload names its system, its lines carry none: never the one the workload
                    // before it left behind.
                    log.System = "";
                    runTick(tick);
                }

                parallelLoad.RunTick();
            }
        }

        using var metricsFile = CreateFile(run.Metrics);
        MetricJson.Write(metrics, metricsFile);
        using var traceFile = CreateFile(run.Trace);
        ChromeTrace.Write(profiler, traceFile);
        return run;
    }

    private static Action<long> StartDiagLoad(Profiler profiler, MetricSampler metrics, JsonLinesLog log) =>
        new DiagLoad(profiler, metrics, log).RunTick;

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
