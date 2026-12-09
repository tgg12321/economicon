// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using System.Globalization;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The <c>diag-load</c> scenario: ten systems of a world, each loading the profiler, the metrics and the log
/// with 100 zones, 100 metric values across 10 series and 10 log lines, so a tick of the world is 1,000 zones,
/// 1,000 values across 100 series and 100 log lines. It reaches the three only through Economicon.Core's
/// public API, as a mod does; the world around it sets the log's tick and system, times each system and
/// samples the tick's metrics. <see cref="DiagModule"/> is what a host registers.
/// </summary>
internal sealed partial class DiagLoad
{
    /// <summary>The systems the load spreads its work over, each one a system of the world.</summary>
    internal const int SystemCount = 10;

    /// <summary>The zones one tick of the load itself opens, beside the one the world opens per system.</summary>
    internal const int ZonesPerTick = SystemCount * StepsPerSystem;

    /// <summary>
    /// The log lines one tick of the load writes: what the limit of its world's log must allow for the load
    /// to write them all.
    /// </summary>
    internal const int LinesPerTick = SystemCount * StepsPerSystem / StepsPerLogLine;

    private const int StepsPerSystem = 100;
    private const int SeriesPerSystem = 10;
    private const int StepsPerLogLine = 10;

    private readonly Profiler _profiler;
    private readonly JsonLinesLogger _logger;
    private readonly string[] _systemNames = new string[SystemCount];

    // The ID of each system, read once here: a tick never builds the text of a name.
    private readonly NamespacedId[] _systemIds = new NamespacedId[SystemCount];

    // A system's series by turns: a counter, then a gauge, so both kinds of instrument carry half the values.
    private readonly Counter<long>[] _counters = new Counter<long>[SystemCount * SeriesPerSystem / 2];
    private readonly Gauge<long>[] _gauges = new Gauge<long>[SystemCount * SeriesPerSystem / 2];

    internal DiagLoad(Profiler profiler, MetricSampler metrics, JsonLinesLog log)
    {
        ArgumentNullException.ThrowIfNull(profiler);
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(log);

        _profiler = profiler;
        _logger = log.CreateLogger("diag.load");

        var meter = metrics.CreateMeter(DiagModule.Pack);
        for (var system = 0; system < SystemCount; system++)
        {
            _systemNames[system] = string.Create(CultureInfo.InvariantCulture, $"system{system}");
            _systemIds[system] = new NamespacedId($"{DiagModule.Pack}:{_systemNames[system]}");
            for (var series = 0; series < SeriesPerSystem; series += 2)
            {
                _counters[PairOf(system, series)] = meter.CreateCounter<long>(SeriesName(system, series));
                _gauges[PairOf(system, series)] = meter.CreateGauge<long>(SeriesName(system, series + 1));
            }
        }
    }

    /// <summary>The ID of the <paramref name="system"/>th system, which is also what its log lines carry.</summary>
    internal NamespacedId SystemId(int system) => _systemIds[system];

    /// <summary>
    /// Runs the <paramref name="system"/>th system's hundred steps. The world has already set the log's tick
    /// and system, and closes the tick's metric samples once every phase has run.
    /// </summary>
    internal void RunSystem(int system)
    {
        for (var step = 0; step < StepsPerSystem; step++)
        {
            using (_profiler.OpenZone(_systemNames[system]))
            {
                RunStep(system, step);
            }
        }
    }

    // Where a series' instrument is in its array: a system has five pairs of a counter and the gauge after it.
    private static int PairOf(int system, int series) => (system * (SeriesPerSystem / 2)) + (series / 2);

    private string SeriesName(int system, int series) =>
        string.Create(CultureInfo.InvariantCulture, $"{DiagModule.Pack}:{_systemNames[system]}.series{series}");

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

    // Both ways a line is written (Economicon.Core, JsonLinesLogger): a log method the build writes, and the
    // typed call written by hand.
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

    [LogMessage(LogLevel.Information, "Step reached")]
    private static partial void LogStepReached(JsonLinesLogger logger);
}
