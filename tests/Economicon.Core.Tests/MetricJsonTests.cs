// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Core.Tests;

public class MetricJsonTests
{
    [Test]
    public void Write_SampledSeries_WritesEachSeriesUnderItsNameWithItsTicksAndValues()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var meter = sampler.CreateMeter("testmod");
        var stock = meter.CreateGauge<long>("testmod:stock");
        var widgets = meter.CreateCounter<long>("testmod:widgets");
        widgets.Add(3);
        widgets.Add(4);
        stock.Record(21);
        sampler.Sample(tick: 10);
        sampler.Sample(tick: 11);
        widgets.Add(5);
        stock.Record(35);
        sampler.Sample(tick: 12);

        using var document = JsonDocument.Parse(JsonOf(sampler));
        var metrics = document.RootElement;

        Assert.That(metrics.GetProperty("series").GetArrayLength(), Is.EqualTo(2));
        Assert.That(NameOf(metrics, series: 0), Is.EqualTo("testmod:stock"));
        Assert.That(SamplesOf(metrics, series: 0), Is.EqualTo(new[] { (10L, 21L), (11L, 21L), (12L, 35L) }));
        Assert.That(NameOf(metrics, series: 1), Is.EqualTo("testmod:widgets"));
        Assert.That(SamplesOf(metrics, series: 1), Is.EqualTo(new[] { (10L, 7L), (11L, 0L), (12L, 5L) }));
    }

    private static byte[] JsonOf(MetricSampler sampler)
    {
        using var json = new MemoryStream();
        MetricJson.Write(sampler, json);
        return json.ToArray();
    }

    private static string NameOf(JsonElement metrics, int series) =>
        metrics.GetProperty("series")[series].GetProperty("name").GetString()!;

    // The file holds the ticks once; a series' values line up with them.
    private static (long Tick, long Value)[] SamplesOf(JsonElement metrics, int series)
    {
        var ticks = metrics.GetProperty("ticks").EnumerateArray().Select(tick => tick.GetInt64());
        var values = metrics.GetProperty("series")[series].GetProperty("values").EnumerateArray()
            .Select(value => value.GetInt64());
        return [.. ticks.Zip(values)];
    }
}
