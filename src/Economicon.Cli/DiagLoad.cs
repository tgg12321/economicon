// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using System.Globalization;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The <c>diag-load</c> scenario: a tick that does nothing but load the profiler, the metrics and the log with
/// 1,000 zones, 1,000 metric values across 100 series and 100 log lines. It reaches the three only through
/// Economicon.Core's public API, as a mod does. Public so the tests and the benchmark can run it.
/// </summary>
public sealed partial class DiagLoad
{
    /// <summary>The zones one tick opens: what a profiler must hold to keep a whole tick.</summary>
    internal const int ZonesPerTick = Systems * StepsPerSystem;

    /// <summary>
    /// The log lines one tick writes: what the limit of its log must allow for the load to write them all.
    /// </summary>
    public const int LinesPerTick = Systems * StepsPerSystem / StepsPerLogLine;

    private const int Systems = 10;
    private const int StepsPerSystem = 100;
    private const int SeriesPerSystem = 10;
    private const int StepsPerLogLine = 10;

    private readonly Profiler _profiler;
    private readonly MetricSampler _metrics;
    private readonly JsonLinesLog _log;
    private readonly JsonLinesLogger _logger;
    private readonly string[] _systemNames = new string[Systems];

    // A system's series by turns: a counter, then a gauge, so both kinds of instrument carry half the values.
    private readonly Counter<long>[] _counters = new Counter<long>[Systems * SeriesPerSystem / 2];
    private readonly Gauge<long>[] _gauges = new Gauge<long>[Systems * SeriesPerSystem / 2];

    public DiagLoad(Profiler profiler, MetricSampler metrics, JsonLinesLog log)
    {
        ArgumentNullException.ThrowIfNull(profiler);
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(log);

        _profiler = profiler;
        _metrics = metrics;
        _log = log;
        _logger = log.CreateLogger("diag.load");

        var meter = metrics.CreateMeter("diag");
        for (var system = 0; system < Systems; system++)
        {
            _systemNames[system] = string.Create(CultureInfo.InvariantCulture, $"system{system}");
            for (var series = 0; series < SeriesPerSystem; series += 2)
            {
                _counters[PairOf(system, series)] = meter.CreateCounter<long>(SeriesName(system, series));
                _gauges[PairOf(system, series)] = meter.CreateGauge<long>(SeriesName(system, series + 1));
            }
        }
    }

    /// <summary>Runs every system's steps as <paramref name="tick"/> and closes the tick's metric samples.</summary>
    public void RunTick(long tick)
    {
        // The benchmark and the tests call this with no run around it, so here it drives the tick itself.
        _log.Tick = tick;
        for (var system = 0; system < Systems; system++)
        {
            _log.System = _systemNames[system];
            for (var step = 0; step < StepsPerSystem; step++)
            {
                using (_profiler.OpenZone(_systemNames[system]))
                {
                    RunStep(system, step);
                }
            }
        }

        _metrics.EndTick(tick);
    }

    // Where a series' instrument is in its array: a system has five pairs of a counter and the gauge after it.
    private static int PairOf(int system, int series) => (system * (SeriesPerSystem / 2)) + (series / 2);

    private string SeriesName(int system, int series) =>
        string.Create(CultureInfo.InvariantCulture, $"diag:{_systemNames[system]}.series{series}");

    private void RunStep(int system, int step)
    {
        var series = step % SeriesPerSystem;
        if (series % 2 == 0)
        {
            _counters[PairOf(system, series)].Add(1);
        }
        else
        {
            _gauges[PairOf(system, series)].Record(step);
        }

        if (step % StepsPerLogLine == 0)
        {
            WriteLogLine(system, step);
        }
    }

    // Both ways a line is written (Economicon.Core, JsonLinesLogger): the package's generated method, which
    // is free for a message without values, and the typed call for one with values.
    private void WriteLogLine(int system, int step)
    {
        if (step / StepsPerLogLine % 2 == 0)
        {
            LogStepReached(_logger);
        }
        else
        {
            _logger.Write(LogLevel.Information, "Step {Step} of {System} done", step, _systemNames[system]);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Step reached")]
    private static partial void LogStepReached(ILogger logger);
}
