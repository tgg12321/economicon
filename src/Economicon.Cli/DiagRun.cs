// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using Economicon.Core;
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

    private const int RandomIdDigits = 6;

    /// <summary>Runs the workload and writes its log, metrics and trace to a new folder in <paramref name="runsFolder"/>.</summary>
    public static DiagRun Write(string runsFolder, TimeProvider time)
    {
        var id = NewId(time);
        var folder = Directory.CreateDirectory(Path.Combine(runsFolder, id)).FullName;
        var run = new DiagRun(
            id,
            Path.Combine(folder, "log.jsonl"),
            Path.Combine(folder, "metrics.json"),
            Path.Combine(folder, "trace.json"));

        var profiler = new Profiler(time, capacity: Ticks * DiagLoad.ZonesPerTick);
        using var metrics = new MetricSampler(capacity: Ticks);
        using (var logFile = CreateFile(run.Log))
        {
            var log = new JsonLinesLog(logFile, World, LogLevel.Information);
            var load = new DiagLoad(profiler, metrics, log);
            for (var tick = 0; tick < Ticks; tick++)
            {
                load.RunTick(tick);
            }

            log.Flush();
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
