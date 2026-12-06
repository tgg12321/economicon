// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using NUnit.Framework;

namespace Economicon.Core.Tests;

public class MetricSamplerTests
{
    [Test]
    public void Sample_CounterAddedSeveralTimesInATick_GivesTheSumOfThatTick()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var widgets = sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");

        widgets.Add(3);
        widgets.Add(4);
        sampler.Sample(tick: 10);
        sampler.Sample(tick: 11);
        widgets.Add(5);
        sampler.Sample(tick: 12);

        Assert.That(sampler.SeriesCount, Is.EqualTo(1));
        Assert.That(sampler.GetSeriesName(0), Is.EqualTo("testmod:widgets"));
        Assert.That(SamplesOf(sampler, series: 0), Is.EqualTo(new[] { (10L, 7L), (11L, 0L), (12L, 5L) }));
    }

    [Test]
    public void Sample_GaugeRecordedSeveralTimesInATick_GivesTheLastValueAndCarriesItForward()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        sampler.Sample(tick: 1);
        stock.Record(100);
        stock.Record(7);
        sampler.Sample(tick: 2);
        sampler.Sample(tick: 3);
        stock.Record(9);
        sampler.Sample(tick: 4);

        Assert.That(SamplesOf(sampler, series: 0), Is.EqualTo(new[] { (1L, 0L), (2L, 7L), (3L, 7L), (4L, 9L) }));
    }

    [Test]
    public void Add_SumOfATickOverflows_Throws()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var widgets = sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");
        widgets.Add(long.MaxValue);

        Assert.That(() => widgets.Add(1), Throws.TypeOf<OverflowException>());
    }

    [Test]
    public void Sample_MoreTicksThanCapacity_KeepsTheLatestInTickOrder()
    {
        using var sampler = new MetricSampler(capacity: 3);
        var widgets = sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");

        SampleTicks(sampler, widgets, firstTick: 1, ticks: 5);

        Assert.That(SamplesOf(sampler, series: 0), Is.EqualTo(new[] { (3L, 30L), (4L, 40L), (5L, 50L) }));
    }

    [TestCase("widgets")]
    [TestCase(":widgets")]
    [TestCase("testmod:")]
    [TestCase("testmod:widgets:made")]
    public void CreateCounter_NameNotPackName_ThrowsNamingTheMetric(string name)
    {
        using var sampler = new MetricSampler(capacity: 4);
        var meter = sampler.CreateMeter("testmod");

        Assert.That(
            () => meter.CreateCounter<long>(name),
            Throws.ArgumentException.With.Message.StartsWith($"Metric '{name}' (meter 'testmod') must be named 'pack:name'."));
        Assert.That(sampler.SeriesCount, Is.Zero);
    }

    [TestCaseSource(nameof(InstrumentsNotSampled))]
    public void CreateInstrument_NotACounterOrGaugeOfLong_ThrowsNamingTheMetric(Func<Meter, Instrument> create)
    {
        using var sampler = new MetricSampler(capacity: 4);
        var meter = sampler.CreateMeter("testmod");

        Assert.That(
            () => create(meter),
            Throws.TypeOf<NotSupportedException>().With.Message.EqualTo(
                "Metric 'testmod:level' (meter 'testmod') is not a Counter<long> or a Gauge<long>; nothing else is sampled."));
        Assert.That(sampler.SeriesCount, Is.Zero);
    }

    [Test]
    public void CreateGauge_NameAlreadyASeries_ThrowsNamingTheMetric()
    {
        using var sampler = new MetricSampler(capacity: 4);
        sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");
        var other = sampler.CreateMeter("othermod");

        Assert.That(
            () => other.CreateGauge<long>("testmod:widgets"),
            Throws.ArgumentException.With.Message.StartsWith(
                "Metric 'testmod:widgets' (meter 'othermod') is already a series of this sampler."));
        Assert.That(sampler.SeriesCount, Is.EqualTo(1));
    }

    [Test]
    public void Add_WithATag_ThrowsNamingTheMetric()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var widgets = sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");

        Assert.That(
            () => widgets.Add(1, new KeyValuePair<string, object?>("good", "grain")),
            Throws.TypeOf<NotSupportedException>().With.Message.EqualTo(
                "Metric 'testmod:widgets' was recorded with tags; a series has none."));
    }

    private static IEnumerable<TestCaseData> InstrumentsNotSampled()
    {
        yield return NotSampled("Counter<int>", meter => meter.CreateCounter<int>("testmod:level"));
        yield return NotSampled("Gauge<double>", meter => meter.CreateGauge<double>("testmod:level"));
        yield return NotSampled("UpDownCounter<long>", meter => meter.CreateUpDownCounter<long>("testmod:level"));
        yield return NotSampled("Histogram<long>", meter => meter.CreateHistogram<long>("testmod:level"));
        yield return NotSampled("ObservableGauge<long>", meter => meter.CreateObservableGauge("testmod:level", () => 1L));
    }

    private static TestCaseData NotSampled(string kind, Func<Meter, Instrument> create) =>
        new TestCaseData(create).SetArgDisplayNames(kind);

    /// <summary>Samples consecutive ticks, adding ten times the tick's number to the counter in each.</summary>
    private static void SampleTicks(MetricSampler sampler, Counter<long> counter, long firstTick, int ticks)
    {
        for (var tick = firstTick; tick < firstTick + ticks; tick++)
        {
            counter.Add(10 * tick);
            sampler.Sample(tick);
        }
    }

    /// <summary>Each sample held for one series, oldest first, as (tick, value).</summary>
    private static (long Tick, long Value)[] SamplesOf(MetricSampler sampler, int series)
    {
        var samples = new (long, long)[sampler.SampleCount];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (sampler.GetTick(i), sampler.GetValue(series, i));
        }

        return samples;
    }
}
