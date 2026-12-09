// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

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
    public void RunTick_OneTick_ClosesAThousandZones()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 2_000) { Capturing = true };
        using var metrics = new MetricSampler(capacity: 4);
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var load = new DiagLoad(profiler, metrics, log);

        load.RunTick(tick: 7);

        Assert.That(profiler.ZonesClosed, Is.EqualTo(1_000));
        Assert.That(profiler.GetRecord(0).Name, Is.EqualTo("system0"));
        Assert.That(profiler.GetRecord(999).Name, Is.EqualTo("system9"));
    }

    [Test]
    public void RunTick_OneTick_SamplesAThousandValuesAcrossAHundredSeries()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 4) { Capturing = true };
        using var metrics = new MetricSampler(capacity: 4);
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var load = new DiagLoad(profiler, metrics, log);

        load.RunTick(tick: 7);

        // A system's ten series take its hundred steps in turn, ten values each: a counter holds how many it
        // was given, a gauge the last step that reached it.
        long[] oneSystem = [10, 91, 10, 93, 10, 95, 10, 97, 10, 99];
        Assert.That(metrics.SampleCount, Is.EqualTo(1));
        Assert.That(metrics.GetTick(0), Is.EqualTo(7));
        Assert.That(metrics.GetSeriesName(0), Is.EqualTo("diag:system0.series0"));
        Assert.That(metrics.GetSeriesName(99), Is.EqualTo("diag:system9.series9"));
        Assert.That(LatestValues(metrics), Is.EqualTo(Enumerable.Repeat(oneSystem, 10).SelectMany(values => values)));
    }

    [Test]
    public void RunTick_OneTick_WritesAHundredLinesHalfOfThemWithValues()
    {
        var profiler = new Profiler(TimeProvider.System, capacity: 4) { Capturing = true };
        using var metrics = new MetricSampler(capacity: 4);
        using var output = new MemoryStream();
        using var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var load = new DiagLoad(profiler, metrics, log);

        load.RunTick(tick: 7);
        log.Flush();

        var lines = Encoding.UTF8.GetString(output.ToArray()).Split('\n');
        Assert.That(lines, Has.Length.EqualTo(101));
        Assert.That(lines[0], Is.EqualTo(
            """{"world":1,"tick":7,"system":"system0","level":"info","category":"diag.load","message":"Step reached"}"""));
        Assert.That(lines[1], Is.EqualTo(
            """{"world":1,"tick":7,"system":"system0","level":"info","category":"diag.load","message":"Step 10 of system0 done"}"""));
        Assert.That(lines[99], Is.EqualTo(
            """{"world":1,"tick":7,"system":"system9","level":"info","category":"diag.load","message":"Step 90 of system9 done"}"""));
        Assert.That(lines.Count(line => line.EndsWith("done\"}", StringComparison.Ordinal)), Is.EqualTo(50));
        Assert.That(lines[100], Is.Empty);
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        // Small rings, wrapped many times over, and a stream that keeps nothing.
        var profiler = new Profiler(TimeProvider.System, capacity: 64) { Capturing = true };
        using var metrics = new MetricSampler(capacity: 64);
        using var output = new LineCountingStream();

        // Below its log's limit, as the benchmark runs it: no line is dropped.
        using var log = new JsonLinesLog(output, world: 1, LogLevel.Information, 2 * DiagLoad.LinesPerTick);
        var load = new DiagLoad(profiler, metrics, log);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));
        log.Flush();

        const int Ticks = WarmUpTicks + MeasuredTicks;
        Assert.That(allocated, Is.Zero);
        Assert.That(profiler.ZonesClosed, Is.EqualTo(Ticks * 1_000));
        Assert.That(metrics.GetTick(metrics.SampleCount - 1), Is.EqualTo(Ticks - 1));
        Assert.That(LatestValues(metrics).Sum(), Is.EqualTo(10 * (50 + 91 + 93 + 95 + 97 + 99)));
        Assert.That(output.Lines, Is.EqualTo(Ticks * 100));
        Assert.That((log.LinesWritten, log.LinesDropped), Is.EqualTo((Ticks * 100L, 0L)));
    }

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
