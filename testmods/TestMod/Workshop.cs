// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace TestMod;

/// <summary>
/// Stands in for a C# mod until the mod loader exists: a workshop that builds widgets each tick and reports
/// it through Economicon.Core's public API alone, with a metric, a log category and a zone of its own.
/// </summary>
public sealed partial class Workshop
{
    private const string SystemName = "workshop";

    private readonly Profiler _profiler;
    private readonly JsonLinesLog _log;
    private readonly JsonLinesLogger _logger;
    private readonly Counter<long> _widgets;

    public Workshop(Profiler profiler, MetricSampler metrics, JsonLinesLog log)
    {
        ArgumentNullException.ThrowIfNull(profiler);
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(log);

        _profiler = profiler;
        _log = log;
        _logger = log.CreateLogger("testmod.workshop");
        _widgets = metrics.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");
    }

    /// <summary>Builds the tick's widgets: one more than the tick's number, so the series tells ticks apart.</summary>
    public void RunTick(long tick)
    {
        _log.Tick = tick;
        _log.System = SystemName;
        using (_profiler.OpenZone("testmod.build"))
        {
            _widgets.Add(tick + 1);
            LogWidgetsBuilt(_logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Widgets built")]
    private static partial void LogWidgetsBuilt(ILogger logger);
}
