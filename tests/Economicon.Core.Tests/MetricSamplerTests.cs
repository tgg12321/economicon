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
