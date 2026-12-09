// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace TestMod;

/// <summary>
/// Stands in for a C# mod until the mod loader exists: a workshop that builds widgets each tick, sells them
/// at the price their batch earns, and reports both through Economicon.Core's public API alone, with metrics,
/// a log category and a zone of its own.
/// </summary>
public sealed partial class Workshop
{
    private const string SystemName = "workshop";

    private readonly Profiler _profiler;
    private readonly JsonLinesLog _log;
    private readonly JsonLinesLogger _logger;
    private readonly Counter<long> _widgets;
    private readonly Counter<long> _earnings;
    private readonly WidgetPricing _pricing = new();

    public Workshop(Profiler profiler, MetricSampler metrics, JsonLinesLog log)
    {
        ArgumentNullException.ThrowIfNull(profiler);
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(log);

        _profiler = profiler;
        _log = log;
        _logger = log.CreateLogger("testmod.workshop");
        var meter = metrics.CreateMeter("testmod");
        _widgets = meter.CreateCounter<long>("testmod:widgets");
        _earnings = meter.CreateCounter<long>("testmod:earnings");
    }

    /// <summary>
    /// Builds the tick's widgets - one more than the tick's number, so the series tells ticks apart - and
    /// sells that batch at the price its size earns.
    /// </summary>
    /// <exception cref="OverflowException">
    /// The batch's money, or the total with it, is outside the range a <see cref="long"/> holds. A tick's
    /// batch is the tick's number, which keeps both far inside it for any run that ends.
    /// </exception>
    public void RunTick(long tick)
    {
        _log.System = SystemName;
        using (_profiler.OpenZone("testmod.build"))
        {
            var widgets = tick + 1;
            _widgets.Add(widgets);
            _earnings.Add(_pricing.Sell(widgets));
            LogWidgetsBuilt(_logger, widgets);
        }
    }

    // Declared the way a mod declares one: the build writes the body as one typed call, so the line costs
    // the tick no allocation (Economicon.Core, LogMessageAttribute).
    [LogMessage(LogLevel.Information, "Built {Widgets} widgets")]
    private static partial void LogWidgetsBuilt(JsonLinesLogger logger, long widgets);
}
