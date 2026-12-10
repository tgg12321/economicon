// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>diag-load</c> scenario as a world runs it: the engine's diag module registers its ten systems, and
/// the world around them sets the log's tick and system, times each one and samples the tick's metrics.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation, and the runtime charges a table
// it shares between threads to whichever thread is calling when another thread's calls fill it (progress.md, T16).
[NonParallelizable]
public class DiagLoadTests
{
    // The scenario's own warm-up (goal m0-diagnostics, Performance). The benchmark measures its 10,000 ticks;
    // here they are as many as keep a Debug build's test inside the fast tier's second on a loaded CI runner,
    // where a tick has cost 2.4 ms against 0.15 ms on an idle PC (questions.md, A1; progress.md, T16).
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 100;

    [Test]
    public void Build_OfTheDiagModule_SchedulesItsTenSystemsInTheirIdOrder()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 4);
        using var metrics = new MetricSampler(capacity: 4);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var world = TheWorld(profiler, metrics, log);

        var scheduled = Enumerable.Range(0, world.SystemCount)
            .Select(order => (world.GetSystem(order).ToString(), world.GetPhase(order)));

        // The engine's command step first, as in every world, then the module's ten.
        Assert.That(world.SystemCount, Is.EqualTo(DiagWorld.Systems + 1));
        Assert.That(
            scheduled,
            Is.EqualTo(Enumerable.Range(0, DiagWorld.Systems)
                .Select(system => ($"diag:system{system}", SystemPhase.Update))
                .Prepend((DiagWorld.CommandStep, SystemPhase.ApplyCommands))));
    }

    [Test]
    public void Advance_OneTick_ClosesTheLoadsThousandZonesInsideOnePerSystem()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 2_000) { Capturing = true };
        using var metrics = new MetricSampler(capacity: 4);
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var world = TheWorld(profiler, metrics, log);

        world.Advance();

        // A record is written when its zone closes, so a system's hundred steps come before the world's zone
        // around them. The tick's first zone is the world's around the engine's command step.
        Assert.That(profiler.ZonesClosed, Is.EqualTo(DiagWorld.ZonesPerTick));
        Assert.That(profiler.GetRecord(0).Name, Is.EqualTo(DiagWorld.CommandStep));
        Assert.That(profiler.GetRecord(1).Name, Is.EqualTo("system0"));
        Assert.That(profiler.GetRecord(DiagWorld.StepsPerSystem + 1).Name, Is.EqualTo("diag:system0"));
        Assert.That(profiler.GetRecord(DiagWorld.ZonesPerTick - 1).Name, Is.EqualTo("diag:system9"));
    }

    [Test]
    public void Advance_OneTick_SamplesAThousandValuesAcrossAHundredSeries()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 4) { Capturing = true };
        using var metrics = new MetricSampler(capacity: 4);
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var world = TheWorld(profiler, metrics, log);

        world.Advance();

        // A system's ten series take its hundred steps in turn, ten values each: a counter holds how many it
        // was given, a gauge the last step that reached it. One sample for the tick, taken by the world.
        long[] oneSystem = [10, 91, 10, 93, 10, 95, 10, 97, 10, 99];
        Assert.That(metrics.SampleCount, Is.EqualTo(1));
        Assert.That(metrics.GetTick(0), Is.Zero);
        Assert.That(metrics.GetSeriesName(0), Is.EqualTo("diag:system0.series0"));
        Assert.That(metrics.GetSeriesName(99), Is.EqualTo("diag:system9.series9"));
        Assert.That(
            LatestValues(metrics),
            Is.EqualTo(Enumerable.Repeat(oneSystem, 10)
                .SelectMany(values => values)
                .Concat(DiagWorld.EngineSeries.Select(_ => 0L))));
    }

    [Test]
    public void Advance_OneTick_WritesAHundredLinesCarryingTheWorldsTickAndSystem()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 4) { Capturing = true };
        using var metrics = new MetricSampler(capacity: 4);
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var world = TheWorld(profiler, metrics, log);

        world.Advance();
        log.Flush();

        var lines = Encoding.UTF8.GetString(output.ToArray()).Split('\n');
        Assert.That(lines, Has.Length.EqualTo(101));
        Assert.That(lines[0], Is.EqualTo(
            """{"world":1,"tick":0,"system":"diag:system0","entity":"","level":"info","category":"diag.load","message":"Step reached"}"""));
        Assert.That(lines[1], Is.EqualTo(
            """{"world":1,"tick":0,"system":"diag:system0","entity":"","level":"info","category":"diag.load","message":"Step 10 of system0 done"}"""));
        Assert.That(lines[99], Is.EqualTo(
            """{"world":1,"tick":0,"system":"diag:system9","entity":"","level":"info","category":"diag.load","message":"Step 90 of system9 done"}"""));
        Assert.That(lines.Count(line => line.EndsWith("done\"}", StringComparison.Ordinal)), Is.EqualTo(50));
        Assert.That(lines[100], Is.Empty);
    }

    [Test]
    public void Advance_AfterWarmUp_AllocatesNothing()
    {
        // Small rings, wrapped many times over, and a stream that keeps nothing.
        var profiler = new Profiler(TimeProvider.System, capacity: 64) { Capturing = true };
        using var metrics = new MetricSampler(capacity: 64);
        using var output = new LineCountingStream();

        // Below its log's limit, as the benchmark runs it: no line is dropped.
        using var log = new JsonLinesLog(output, world: 1, LogLevel.Information, 2 * DiagModule.LinesPerTick);
        var world = TheWorld(profiler, metrics, log, timedTicks: 8);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());
        log.Flush();

        const int Ticks = WarmUpTicks + MeasuredTicks;
        Assert.That(allocated, Is.Zero);
        Assert.That(profiler.ZonesClosed, Is.EqualTo(Ticks * DiagWorld.ZonesPerTick));
        Assert.That(metrics.GetTick(metrics.SampleCount - 1), Is.EqualTo(Ticks - 1));
        Assert.That(LatestValues(metrics).Sum(), Is.EqualTo(10 * (50 + 91 + 93 + 95 + 97 + 99)));
        Assert.That(output.Lines, Is.EqualTo(Ticks * 100));
        Assert.That((log.LinesWritten, log.LinesDropped), Is.EqualTo((Ticks * 100L, 0L)));
    }

    private static World TheWorld(
        Profiler profiler, MetricSampler metrics, JsonLinesLog log, int timedTicks = 1) =>
        DiagWorld.Of(TimeProvider.System, profiler, metrics, log, timedTicks);

    private static long[] LatestValues(MetricSampler metrics)
    {
        var values = new long[metrics.SeriesCount];
        for (var series = 0; series < values.Length; series++)
        {
            values[series] = metrics.GetValue(series, metrics.SampleCount - 1);
        }

        return values;
    }
}
