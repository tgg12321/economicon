// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace TestMod;

/// <summary>
/// Stands in for a C# mod until the mod loader exists: a workshop that builds widgets each tick, sells them
/// at the price their batch earns, and reports both through Economicon.Core's public API alone, with metrics,
/// a log category and a zone of its own. <see cref="WorkshopModule"/> is what puts it in a world, which names
/// its system on every line it writes.
/// </summary>
public sealed partial class Workshop
{
    private readonly Profiler _profiler;
    private readonly JsonLinesLogger _logger;
    private readonly Counter<long> _widgets;
    private readonly Counter<long> _earnings;
    private readonly WidgetPricing _pricing = new();

    public Workshop(Profiler profiler, MetricSampler metrics, JsonLinesLog log, long widgetsAlreadyBuilt = 0)
    {
        ArgumentNullException.ThrowIfNull(profiler);
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(log);

        Built = widgetsAlreadyBuilt;
        _profiler = profiler;
        _logger = log.CreateLogger("testmod.workshop");
        var meter = metrics.CreateMeter("testmod");
        _widgets = meter.CreateCounter<long>("testmod:widgets");
        _earnings = meter.CreateCounter<long>("testmod:earnings");
    }

    /// <summary>
    /// The widgets the latest tick built; none until one has run. What the mod's own rule reads
    /// (<see cref="WorkshopModule"/>), so a rule of a mod's is checked against state the mod keeps itself.
    /// </summary>
    public long Batch { get; private set; }

    /// <summary>
    /// Every widget this workshop has built, the ones it was built holding included: a count the mod keeps in
    /// the engine's exact arithmetic, which fails rather than wrapping when it leaves the range.
    /// </summary>
    public long Built { get; private set; }

    /// <summary>
    /// Builds the tick's widgets - one more than the tick's number, so the series tells ticks apart - adds
    /// them to what the workshop has built and sells that batch at the price its size earns.
    /// </summary>
    /// <exception cref="OverflowException">
    /// The widgets built, the batch's money, or the total with it, is outside the range a <see cref="long"/>
    /// holds. A tick's batch is the tick's number, which keeps all three far inside it for any run that ends
    /// in a workshop that started empty.
    /// </exception>
    public void RunTick(long tick)
    {
        using (_profiler.OpenZone("testmod.build"))
        {
            var widgets = tick + 1;
            Batch = widgets;
            Built = DMath.Add(Built, widgets);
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
