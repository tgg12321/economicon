// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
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

    [Test]
    public void Write_SameSamplesFromInstrumentsCreatedInAnotherOrder_GivesIdenticalBytes()
    {
        using var first = new MetricSampler(capacity: 4);
        var firstMeter = first.CreateMeter("testmod");
        var firstWidgets = firstMeter.CreateCounter<long>("testmod:widgets");
        var firstStock = firstMeter.CreateGauge<long>("testmod:stock");
        using var second = new MetricSampler(capacity: 4);
        var secondMeter = second.CreateMeter("testmod");
        var secondStock = secondMeter.CreateGauge<long>("testmod:stock");
        var secondWidgets = secondMeter.CreateCounter<long>("testmod:widgets");

        firstWidgets.Add(7);
        firstStock.Record(21);
        first.Sample(tick: 1);
        secondWidgets.Add(7);
        secondStock.Record(21);
        second.Sample(tick: 1);

        Assert.That(JsonOf(second), Is.EqualTo(JsonOf(first)));
    }

    // Ordinal, by character code: capitals come before small letters, on every machine.
    [Test]
    public void Write_SeveralSeries_WritesThemInOrdinalOrderOfTheirNames()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var meter = sampler.CreateMeter("testmod");
        meter.CreateCounter<long>("b:widgets");
        meter.CreateCounter<long>("a:widgets");
        meter.CreateCounter<long>("B:widgets");

        using var document = JsonDocument.Parse(JsonOf(sampler));
        var metrics = document.RootElement;

        Assert.That(NameOf(metrics, series: 0), Is.EqualTo("B:widgets"));
        Assert.That(NameOf(metrics, series: 1), Is.EqualTo("a:widgets"));
        Assert.That(NameOf(metrics, series: 2), Is.EqualTo("b:widgets"));
    }

    // The bytes two runs, two machines and the JIT and NativeAOT builds must agree on: one line, no line end, no
    // byte order mark, and a long written whole, never through a float.
    [Test]
    public void Write_SampledSeries_WritesExactlyTheseBytes()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");
        stock.Record(long.MinValue);
        sampler.Sample(tick: 1);
        stock.Record(long.MaxValue);
        sampler.Sample(tick: 2);

        var json = Encoding.UTF8.GetString(JsonOf(sampler));

        Assert.That(json, Is.EqualTo(
            """{"ticks":[1,2],"series":[{"name":"testmod:stock","values":[-9223372036854775808,9223372036854775807]}]}"""));
    }

    [Test]
    public void Write_NameWithCharactersJsonMustEscape_EscapesThem()
    {
        const string name = "testmod:say \"hi\" \\ tab\there\nnext\u0001 é";
        using var sampler = new MetricSampler(capacity: 4);
        sampler.CreateMeter("testmod").CreateCounter<long>(name);

        var json = JsonOf(sampler);

        // Which escape is used is the writer's choice; the parser reads the name back whichever it is.
        using var document = JsonDocument.Parse(json);
        Assert.That(NameOf(document.RootElement, series: 0), Is.EqualTo(name));
        Assert.That(
            Encoding.UTF8.GetString(json),
            Does.Not.Contain("\"hi\"").And.Not.Contain("\t").And.Not.Contain("\n").And.Not.Contain("\u0001"));
    }

    [Test]
    public void Write_NoSampler_ThrowsNamingSampler()
    {
        Assert.That(
            () => MetricJson.Write(null!, new MemoryStream()),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("sampler"));
    }

    [Test]
    public void Write_NoOutput_ThrowsNamingOutput()
    {
        using var sampler = new MetricSampler(capacity: 4);

        Assert.That(
            () => MetricJson.Write(sampler, null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("output"));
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
