// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Economicon.Core;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A mod's own allocation test: the stand-in mod's tick, measured with Economicon.Testing's public API as a
/// mod's or a game's test project would.
/// </summary>
// Apart from the fixtures that run in parallel, as Allocation.Measure asks of a fixture that measures.
[NonParallelizable]
public class WorkshopTests
{
    // The workshop's tick is one zone, two counters, one priced batch and one log line, so a thousand of them
    // cost a Debug build well under a millisecond each, and one small object a tick would read as 32,000 bytes.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 1_000;

    // What the batches of all 1,100 ticks earn, recorded from a run and the same on every machine: the price
    // and the money are integer arithmetic throughout (WidgetPricingTests).
    private const long EarnedByEveryTick = 200_883_876;

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        // A small profiler ring, wrapped many times over, and a stream that keeps nothing.
        var profiler = new Profiler(TimeProvider.System, capacity: 64);
        using var metrics = new MetricSampler(capacity: 1);
        using var output = new LineCountingStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var workshop = new Workshop(profiler, metrics, log);

        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => workshop.RunTick(tick));
        log.Flush();
        metrics.Sample(tick: 0);

        const int Ticks = WarmUpTicks + MeasuredTicks;
        Assert.That(allocated, Is.Zero);
        Assert.That(profiler.ZonesClosed, Is.EqualTo(Ticks));
        Assert.That(output.Lines, Is.EqualTo(Ticks));

        // Tick n builds n + 1 widgets, and nothing sampled them on the way.
        Assert.That(metrics.GetValue(series: 0, sample: 0), Is.EqualTo(Ticks * (Ticks + 1) / 2));

        // And sells that batch at the price its size earns: the money the mod made, through the same metric
        // path as the widgets, so an agent reads it without a window (.claude/rules/visibility.md).
        Assert.That(metrics.GetValue(series: 1, sample: 0), Is.EqualTo(EarnedByEveryTick));
    }

    [Test]
    public void RunTick_WritesTheLineItsLogMethodDeclares()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 8);
        using var metrics = new MetricSampler(capacity: 1);
        using var output = new MemoryStream();
        var log = new JsonLinesLog(output, world: 1, LogLevel.Information) { Tick = 4, System = "testmod:workshop" };
        var workshop = new Workshop(profiler, metrics, log);

        // The world names the running system on the log (here by hand, as the tick would).
        workshop.RunTick(tick: 4);
        log.Flush();

        // The build wrote the body of the mod's own log method, so the batch the tick built reaches the line
        // (Workshop.LogWidgetsBuilt): tick 4 builds five widgets.
        Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo(
            """
            {"world":1,"tick":4,"system":"testmod:workshop","entity":"","level":"info","category":"testmod.workshop","message":"Built 5 widgets"}
            """ + "\n"));
    }

    [Test]
    public void EconomiconTesting_ShowsNoAssemblyItsInternals()
    {
        // With no friend at all, a mod's tests and the engine's own reach the helper through the same public API.
        var friends = typeof(Allocation).Assembly.GetCustomAttributes<InternalsVisibleToAttribute>();

        Assert.That(friends, Is.Empty);
    }
}
