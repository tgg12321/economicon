// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Apart from the fixtures that run in parallel: this one measures allocation, and the runtime charges a table
// it shares between threads to whichever thread is calling when another thread's calls fill it (progress.md, T16).
[NonParallelizable]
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

    [Test]
    public void Sample_TwoSamplersWithTheSameMetric_EachHoldsOnlyItsOwnValues()
    {
        using var first = new MetricSampler(capacity: 4);
        using var second = new MetricSampler(capacity: 4);
        using var noSampler = new Meter("testmod");
        var firstWidgets = first.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");
        var secondWidgets = second.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");
        var strays = noSampler.CreateCounter<long>("testmod:strays");

        firstWidgets.Add(1);
        secondWidgets.Add(1000);
        strays.Add(5);
        first.Sample(tick: 1);
        second.Sample(tick: 1);

        Assert.That(first.SeriesCount, Is.EqualTo(1));
        Assert.That(SamplesOf(first, series: 0), Is.EqualTo(new[] { (1L, 1L) }));
        Assert.That(second.SeriesCount, Is.EqualTo(1));
        Assert.That(SamplesOf(second, series: 0), Is.EqualTo(new[] { (1L, 1000L) }));
    }

    [Test]
    public void Sample_SeriesMadeAfterSamplingBegan_HasZeroForTheTicksBeforeIt()
    {
        using var sampler = new MetricSampler(capacity: 3);
        var meter = sampler.CreateMeter("testmod");
        var widgets = meter.CreateCounter<long>("testmod:widgets");
        SampleTicks(sampler, widgets, firstTick: 1, ticks: 4);

        var stock = meter.CreateGauge<long>("testmod:stock");
        stock.Record(8);
        sampler.Sample(tick: 5);

        Assert.That(sampler.GetSeriesName(1), Is.EqualTo("testmod:stock"));
        Assert.That(SamplesOf(sampler, series: 1), Is.EqualTo(new[] { (3L, 0L), (4L, 0L), (5L, 8L) }));
    }

    [Test]
    public void Dispose_WithAMeterMade_TakesItsInstrumentsOutOfTheProcess()
    {
        var sampler = new MetricSampler(capacity: 4);
        sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");

        sampler.Dispose();

        Assert.That(InstrumentsALaterListenerIsToldOf(sampler), Is.Empty);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_CapacityNotPositive_ThrowsNamingCapacity(int capacity)
    {
        Assert.That(
            () => new MetricSampler(capacity),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("capacity"));
    }

    [TestCase(-1)]
    [TestCase(1)]
    public void GetSeriesName_NoSuchSeries_ThrowsNamingSeries(int series)
    {
        using var sampler = SamplerWithOneSeriesAndTwoSamples();

        Assert.That(
            () => sampler.GetSeriesName(series),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("series"));
    }

    [TestCase(-1)]
    [TestCase(2)]
    public void GetTick_SampleOutsideThoseHeld_ThrowsNamingSample(int sample)
    {
        using var sampler = SamplerWithOneSeriesAndTwoSamples();

        Assert.That(
            () => sampler.GetTick(sample),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("sample"));
    }

    [TestCase(-1, 0, "series")]
    [TestCase(1, 0, "series")]
    [TestCase(0, -1, "sample")]
    [TestCase(0, 2, "sample")]
    public void GetValue_NoSuchSeriesOrSample_ThrowsNamingIt(int series, int sample, string parameter)
    {
        using var sampler = SamplerWithOneSeriesAndTwoSamples();

        Assert.That(
            () => sampler.GetValue(series, sample),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo(parameter));
    }

    [Test]
    public void AddRecordAndSample_AfterWarmUp_AllocateNothing()
    {
        // A capacity far below the tick count so the ring wraps.
        using var sampler = new MetricSampler(capacity: 64);
        var meter = sampler.CreateMeter("testmod");
        var widgets = meter.CreateCounter<long>("testmod:widgets");
        var stock = meter.CreateGauge<long>("testmod:stock");

        var allocated = Allocation.Measure(
            warmUpRuns: 100, measuredRuns: 1_000, tick => RecordAndSampleATick(sampler, widgets, stock, tick));

        Assert.That(allocated, Is.Zero);
        Assert.That(SamplesOf(sampler, series: 0)[^1], Is.EqualTo((1_099L, 10L)));
        Assert.That(SamplesOf(sampler, series: 1)[^1], Is.EqualTo((1_099L, 1_099L)));
    }

    // Every reason a name can fail the one rule the engine has for an ID (NamespacedId), the metric's message
    // naming it: a series left out of the report because of its name is a metric nobody can see.
    [TestCase("widgets", "it has no colon")]
    [TestCase(":widgets", "its pack, before the colon, is empty")]
    [TestCase("testmod:", "its name, after the colon, is empty")]
    [TestCase("testmod:widgets:made", "it has more than one colon")]
    [TestCase("testmod:Widgets", "'W' at 8 is not allowed")]
    [TestCase("testmod:widgets made", "' ' at 15 is not allowed")]
    public void CreateCounter_NameNotPackName_ThrowsNamingTheMetric(string name, string reason)
    {
        using var sampler = new MetricSampler(capacity: 4);
        var meter = sampler.CreateMeter("testmod");

        Assert.That(
            () => meter.CreateCounter<long>(name),
            Throws.ArgumentException.With.Message.StartsWith(
                $"Metric '{name}' (meter 'testmod') must be named 'pack:name': {reason}"));
        Assert.That(sampler.SeriesCount, Is.Zero);
    }

    [Test]
    public void CreateCounter_NameOverTheIdLengthLimit_ThrowsNamingTheLimit()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var meter = sampler.CreateMeter("testmod");
        var name = "testmod:" + new string('w', NamespacedId.MaxLength);

        Assert.That(
            () => meter.CreateCounter<long>(name),
            Throws.ArgumentException.With.Message.StartsWith(
                $"Metric '{name}' (meter 'testmod') must be named 'pack:name': it is 136 characters, over the limit of 128"));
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

    /// <summary>Adds to the counter ten times, records the tick's number on the gauge ten times, and samples.</summary>
    private static void RecordAndSampleATick(
        MetricSampler sampler, Counter<long> counter, Gauge<long> gauge, long tick)
    {
        for (var i = 0; i < 10; i++)
        {
            counter.Add(1);
            gauge.Record(tick);
        }

        sampler.Sample(tick);
    }

    private static MetricSampler SamplerWithOneSeriesAndTwoSamples()
    {
        var sampler = new MetricSampler(capacity: 4);
        var widgets = sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");
        SampleTicks(sampler, widgets, firstTick: 1, ticks: 2);
        return sampler;
    }

    /// <summary>The names of the sampler's instruments that a listener started now gets to hear of.</summary>
    private static List<string> InstrumentsALaterListenerIsToldOf(MetricSampler sampler)
    {
        var names = new List<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, _) =>
        {
            if (ReferenceEquals(instrument.Meter.Scope, sampler))
            {
                names.Add(instrument.Name);
            }
        };
        listener.Start();
        return names;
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
