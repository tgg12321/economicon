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
    public void EndTick_CounterAddedSeveralTimesInATick_GivesTheSumOfThatTick()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var widgets = sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");

        widgets.Add(3);
        widgets.Add(4);
        sampler.EndTick(tick: 10);
        sampler.EndTick(tick: 11);
        widgets.Add(5);
        sampler.EndTick(tick: 12);

        Assert.That(sampler.SeriesCount, Is.EqualTo(1));
        Assert.That(sampler.GetSeriesName(0), Is.EqualTo("testmod:widgets"));
        Assert.That(SamplesOf(sampler, series: 0), Is.EqualTo(new[] { (10L, 7L), (11L, 0L), (12L, 5L) }));
    }

    [Test]
    public void EndTick_GaugeRecordedSeveralTimesInATick_GivesTheLastValueAndCarriesItForward()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        sampler.EndTick(tick: 1);
        stock.Record(100);
        stock.Record(7);
        sampler.EndTick(tick: 2);
        sampler.EndTick(tick: 3);
        stock.Record(9);
        sampler.EndTick(tick: 4);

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
    public void EndTick_MoreTicksThanCapacity_KeepsTheLatestInTickOrder()
    {
        using var sampler = new MetricSampler(capacity: 3);
        var widgets = sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");

        SampleTicks(sampler, widgets, firstTick: 1, ticks: 5);

        Assert.That(SamplesOf(sampler, series: 0), Is.EqualTo(new[] { (3L, 30L), (4L, 40L), (5L, 50L) }));
    }

    [Test]
    public void EndTick_ThirtyTicksOfASamplerThatPublishesEveryTen_HoldsThreeSamplesEachOfItsTenTicksAndNoneBetween()
    {
        using var sampler = new MetricSampler(capacity: 8, ticksPerSample: 10);
        var meter = sampler.CreateMeter("testmod");
        var widgets = meter.CreateCounter<long>("testmod:widgets");
        var stock = meter.CreateGauge<long>("testmod:stock");

        var samplesHeldAfterEachTick = RunTicks(sampler, widgets, stock, ticks: 30);

        Assert.Multiple(() =>
        {
            // Tick n adds n + 1 widgets and leaves a stock of 100 + n: a counter's sample is what its ten
            // ticks added, a gauge's the last value of the ten.
            Assert.That(SamplesOf(sampler, series: 0), Is.EqualTo(new[] { (9L, 55L), (19L, 155L), (29L, 255L) }));
            Assert.That(SamplesOf(sampler, series: 1), Is.EqualTo(new[] { (9L, 109L), (19L, 119L), (29L, 129L) }));
            Assert.That(samplesHeldAfterEachTick, Is.EqualTo(Enumerable.Range(1, 30).Select(ticksEnded => ticksEnded / 10)));
        });
    }

    // What a tick records stays in its series until the tick that publishes, whichever ticks those are: the
    // sampler counts the ticks it was told of and does not read their numbers.
    [Test]
    public void EndTick_TicksNumberedFromAnywhere_PublishesAtEveryTenthTickItWasToldOf()
    {
        using var sampler = new MetricSampler(capacity: 8, ticksPerSample: 10);
        var widgets = sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");

        SampleTicks(sampler, widgets, firstTick: 1_234, ticks: 25);

        // Ten times each tick's number, summed over ticks 1,234 to 1,243 and 1,244 to 1,253.
        Assert.That(SamplesOf(sampler, series: 0), Is.EqualTo(new[] { (1_243L, 123_850L), (1_253L, 124_850L) }));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_TicksPerSampleNotPositive_ThrowsNamingIt(int ticksPerSample)
    {
        Assert.That(
            () => new MetricSampler(capacity: 4, ticksPerSample),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("ticksPerSample"));
    }

    [Test]
    public void AddRecordAndEndTick_OfASamplerThatPublishesEveryTenTicksAfterWarmUp_AllocateNothing()
    {
        // A capacity far below the sample count so the ring wraps.
        using var sampler = new MetricSampler(capacity: 16, ticksPerSample: 10);
        var meter = sampler.CreateMeter("testmod");
        var widgets = meter.CreateCounter<long>("testmod:widgets");
        var stock = meter.CreateGauge<long>("testmod:stock");

        var allocated = Allocation.Measure(
            warmUpRuns: 100, measuredRuns: 1_000, tick => RecordAndSampleATick(sampler, widgets, stock, tick));

        // Ten additions of one a tick for ten ticks, and the last tick's number.
        Assert.That(allocated, Is.Zero);
        Assert.That(sampler.SampleCount, Is.EqualTo(16));
        Assert.That(SamplesOf(sampler, series: 0)[^1], Is.EqualTo((1_099L, 100L)));
        Assert.That(SamplesOf(sampler, series: 1)[^1], Is.EqualTo((1_099L, 1_099L)));
    }

    [Test]
    public void EndTick_TwoSamplersWithTheSameMetric_EachHoldsOnlyItsOwnValues()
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
        first.EndTick(tick: 1);
        second.EndTick(tick: 1);

        Assert.That(first.SeriesCount, Is.EqualTo(1));
        Assert.That(SamplesOf(first, series: 0), Is.EqualTo(new[] { (1L, 1L) }));
        Assert.That(second.SeriesCount, Is.EqualTo(1));
        Assert.That(SamplesOf(second, series: 0), Is.EqualTo(new[] { (1L, 1000L) }));
    }

    [Test]
    public void EndTick_SeriesMadeAfterSamplingBegan_HasZeroForTheTicksBeforeIt()
    {
        using var sampler = new MetricSampler(capacity: 3);
        var meter = sampler.CreateMeter("testmod");
        var widgets = meter.CreateCounter<long>("testmod:widgets");
        SampleTicks(sampler, widgets, firstTick: 1, ticks: 4);

        var stock = meter.CreateGauge<long>("testmod:stock");
        stock.Record(8);
        sampler.EndTick(tick: 5);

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
        // A capacity far below the tick count so the ring wraps, and 1,100 samples so the measured runs
        // include a sample that closes a point of every merged level at once (the thousandth).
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

    // The merged levels: level 1 merges ten samples, level 2 ten of those and level 3 ten of those, so the
    // oldest samples a sampler holds cost ten, a hundred and a thousand times less memory than the latest.
    [Test]
    public void EndTick_AsManySamplesAsALevelMerges_MergesThemIntoOnePointOverTheirTicks()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        SampleValues(sampler, stock, firstTick: 1, [3, 9, 1, 4, 4, 4, 4, 4, 4, 13]);

        Assert.Multiple(() =>
        {
            Assert.That(sampler.LevelCount, Is.EqualTo(4));
            Assert.That(sampler.SampleCountAt(level: 1), Is.EqualTo(1));

            // The ten values sum to 50, so their average is 5.
            Assert.That(
                sampler.GetSampleAt(level: 1, series: 0, sample: 0),
                Is.EqualTo(new MergedSample(FirstTick: 1, LastTick: 10, Least: 1, Greatest: 13, Average: 5)));
        });
    }

    // The point keeps the greatest of its whole span and not the sample it closed on: over a stream that
    // falls the greatest is the first sample, which a merge that took the latest value would have lost.
    [Test]
    public void EndTick_AsManySamplesAsALevelMergesAndFalling_KeepsTheGreatestOfTheSpanAndNotItsLastSample()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        SampleValues(sampler, stock, firstTick: 1, [10, 9, 8, 7, 6, 5, 4, 3, 2, 1]);

        // The ten values sum to 55, so their average over the ten ticks is 5.
        Assert.That(
            sampler.GetSampleAt(level: 1, series: 0, sample: 0),
            Is.EqualTo(new MergedSample(FirstTick: 1, LastTick: 10, Least: 1, Greatest: 10, Average: 5)));
    }

    [Test]
    public void EndTick_FewerSamplesThanALevelMerges_HoldsNoPointOfThatLevelYet()
    {
        using var sampler = new MetricSampler(capacity: 16);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        SampleValues(sampler, stock, firstTick: 1, [1, 2, 3, 4, 5, 6, 7, 8, 9]);

        Assert.Multiple(() =>
        {
            Assert.That(sampler.SampleCountAt(level: 0), Is.EqualTo(9));
            Assert.That(sampler.SampleCountAt(level: 1), Is.Zero);
        });
    }

    // A point of level 2 is ten points of level 1 merged, not the hundred samples read again: its average is
    // the average of all hundred samples, which an average of ten averages would not always be.
    [Test]
    public void EndTick_AHundredSamples_MergesTenPointsOfALevelIntoOneOfTheLevelAbove()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        SampleValues(sampler, stock, firstTick: 1, ValuesCountingUpTo(100));

        Assert.Multiple(() =>
        {
            Assert.That(sampler.SampleCountAt(level: 2), Is.EqualTo(1));

            // The values 1 to 100 sum to 5,050, so their average of 50.5 is kept as the whole number 50.
            Assert.That(
                sampler.GetSampleAt(level: 2, series: 0, sample: 0),
                Is.EqualTo(new MergedSample(FirstTick: 1, LastTick: 100, Least: 1, Greatest: 100, Average: 50)));
            Assert.That(sampler.SampleCountAt(level: 3), Is.Zero);
        });
    }

    [Test]
    public void EndTick_MoreMergedPointsThanALevelHolds_KeepsTheLatestOfThem()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        SampleValues(sampler, stock, firstTick: 1, ValuesCountingUpTo(60));

        Assert.Multiple(() =>
        {
            Assert.That(sampler.SampleCountAt(level: 1), Is.EqualTo(4));

            // Six points of ten samples closed, of which a level of four holds the last four: ticks 21 on.
            Assert.That(
                sampler.GetSampleAt(level: 1, series: 0, sample: 0),
                Is.EqualTo(new MergedSample(FirstTick: 21, LastTick: 30, Least: 21, Greatest: 30, Average: 25)));
            Assert.That(
                sampler.GetSampleAt(level: 1, series: 0, sample: 3),
                Is.EqualTo(new MergedSample(FirstTick: 51, LastTick: 60, Least: 51, Greatest: 60, Average: 55)));
        });
    }

    // A sample is any long a gauge was recorded at, so merging must hold the sum of a thousand of the
    // greatest of them: a series that refused the values an idle game's coins reach would be no series.
    [Test]
    public void EndTick_AThousandSamplesOfTheGreatestValueALongHolds_MergesThemWithoutOverflowing()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        SampleValues(sampler, stock, firstTick: 1, TheGreatestValue(1_000));

        Assert.That(
            sampler.GetSampleAt(level: 3, series: 0, sample: 0),
            Is.EqualTo(new MergedSample(
                FirstTick: 1,
                LastTick: 1_000,
                Least: long.MaxValue,
                Greatest: long.MaxValue,
                Average: long.MaxValue)));
    }

    // What the goal asks of the merging: a series' memory does not grow with the run.
    [Test]
    public void EndTick_AThousandSamplesAndAMillion_CostASeriesTheSameBytes()
    {
        var afterAThousand = BytesOfOneSeriesOver(samples: 1_000);
        var afterAMillion = BytesOfOneSeriesOver(samples: 1_000_000);

        Assert.That(afterAMillion, Is.EqualTo(afterAThousand));
    }

    // No float, no clock and no unordered iteration take part in a merge, so the same samples merge the same
    // way in every run and on every machine.
    [Test]
    public void EndTick_TheSameSamplesInTwoSamplers_GiveTheSameMergedPoints()
    {
        var first = MergedPointsOver(ValuesCountingUpTo(1_000));
        var second = MergedPointsOver(ValuesCountingUpTo(1_000));

        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public void GetSampleAt_LevelZero_GivesTheSamplesOwnValueAsItsLeastGreatestAndAverage()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        SampleValues(sampler, stock, firstTick: 7, [3, 9]);

        Assert.That(
            sampler.GetSampleAt(level: 0, series: 0, sample: 1),
            Is.EqualTo(new MergedSample(FirstTick: 8, LastTick: 8, Least: 9, Greatest: 9, Average: 9)));
    }

    [TestCase(-1, 0, 0, "level")]
    [TestCase(4, 0, 0, "level")]
    [TestCase(0, 1, 0, "series")]
    [TestCase(0, 0, 2, "sample")]
    [TestCase(1, 0, 0, "sample")]
    public void GetSampleAt_NoSuchLevelSeriesOrSample_ThrowsNamingIt(
        int level, int series, int sample, string parameter)
    {
        using var sampler = SamplerWithOneSeriesAndTwoSamples();

        Assert.That(
            () => sampler.GetSampleAt(level, series, sample),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo(parameter));
    }

    [TestCase(-1)]
    [TestCase(4)]
    public void SampleCountAt_NoSuchLevel_ThrowsNamingLevel(int level)
    {
        using var sampler = SamplerWithOneSeriesAndTwoSamples();

        Assert.That(
            () => sampler.SampleCountAt(level),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("level"));
    }

    [Test]
    public void HistoryLength_OfASamplerThatHasSampledNothing_IsZero()
    {
        using var sampler = new MetricSampler(capacity: 4);
        sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");

        Assert.That(sampler.HistoryLength, Is.Zero);
    }

    [Test]
    public void HistoryLength_OfASeriesWithNoMergedPointOlderThanItsSamples_IsItsSampleCount()
    {
        using var sampler = new MetricSampler(capacity: 16);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        SampleValues(sampler, stock, firstTick: 1, ValuesCountingUpTo(5));

        Assert.That(sampler.HistoryLength, Is.EqualTo(5));
    }

    [Test]
    public void GetHistoryAt_OfASeriesOfOneSample_GivesThatSampleAlone()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        SampleValues(sampler, stock, firstTick: 7, [3]);

        Assert.That(sampler.HistoryLength, Is.EqualTo(1));
        Assert.That(
            sampler.GetHistoryAt(series: 0, sample: 0),
            Is.EqualTo(new MergedSample(FirstTick: 7, LastTick: 7, Least: 3, Greatest: 3, Average: 3)));
    }

    // The whole point of the merged levels for a reader: the history runs from the oldest merged point to
    // the latest sample, each merged point older than every sample the level below it still holds, so a
    // walk over it reads a tick at most once.
    [Test]
    public void GetHistoryAt_OfASeriesWhoseOlderSamplesHaveMerged_WalksTheMergedPointsBeforeTheSamples()
    {
        using var sampler = new MetricSampler(capacity: 4);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        SampleValues(sampler, stock, firstTick: 1, ValuesCountingUpTo(25));

        Assert.That(HistoryOf(sampler, series: 0), Is.EqualTo(new[]
        {
            new MergedSample(FirstTick: 1, LastTick: 10, Least: 1, Greatest: 10, Average: 5),
            new MergedSample(FirstTick: 11, LastTick: 20, Least: 11, Greatest: 20, Average: 15),
            new MergedSample(FirstTick: 22, LastTick: 22, Least: 22, Greatest: 22, Average: 22),
            new MergedSample(FirstTick: 23, LastTick: 23, Least: 23, Greatest: 23, Average: 23),
            new MergedSample(FirstTick: 24, LastTick: 24, Least: 24, Greatest: 24, Average: 24),
            new MergedSample(FirstTick: 25, LastTick: 25, Least: 25, Greatest: 25, Average: 25),
        }));
    }

    // goal.md, Done when: a series read after a million ticks still says what the run began with. Its oldest
    // point is of the coarsest level, which covers a thousand samples, so it spans the first thousand ticks.
    [Test]
    public void GetHistoryAt_AfterAMillionSamples_ReachesBackToTheFirstTickTheSeriesWasSampledAt()
    {
        using var sampler = new MetricSampler(capacity: 1_024);
        sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");

        SampleTicks(sampler, firstTick: 1, ticks: 1_000_000);

        Assert.That(
            sampler.GetHistoryAt(series: 0, sample: 0),
            Is.EqualTo(new MergedSample(FirstTick: 1, LastTick: 1_000, Least: 0, Greatest: 0, Average: 0)));
    }

    [Test]
    public void GetHistoryAt_AfterAMillionSamples_EndsAtTheLatestTickSampled()
    {
        using var sampler = new MetricSampler(capacity: 1_024);
        sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");

        SampleTicks(sampler, firstTick: 1, ticks: 1_000_000);

        var latest = sampler.GetHistoryAt(series: 0, sample: sampler.HistoryLength - 1);
        Assert.That((latest.FirstTick, latest.LastTick), Is.EqualTo((1_000_000L, 1_000_000L)));
    }

    [TestCase(0, -1, "sample")]
    [TestCase(0, 2, "sample")]
    [TestCase(1, 0, "series")]
    public void GetHistoryAt_NoSuchSeriesOrSample_ThrowsNamingIt(int series, int sample, string parameter)
    {
        using var sampler = SamplerWithOneSeriesAndTwoSamples();

        Assert.That(
            () => sampler.GetHistoryAt(series, sample),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo(parameter));
    }

    // What a run report reads of every series as each tick closes: merging the older samples must leave the
    // sample of the tick that just closed where it was (Economicon.Cli, RunMetrics).
    [Test]
    public void GetValue_OfASamplerHoldingTheLatestTickAlone_GivesEachTicksOwnSampleWhileLevelsMerge()
    {
        using var sampler = new MetricSampler(capacity: 1);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");

        var valueAfterEachTick = ValueAfterEachTick(sampler, stock, ValuesCountingUpTo(1_000));

        Assert.That(valueAfterEachTick, Is.EqualTo(ValuesCountingUpTo(1_000)));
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

        sampler.EndTick(tick);
    }

    /// <summary>
    /// Runs ticks 0 onwards, each adding one widget more than its number and recording a stock of 100 more,
    /// and gives how many samples the sampler held after each.
    /// </summary>
    private static int[] RunTicks(MetricSampler sampler, Counter<long> widgets, Gauge<long> stock, int ticks)
    {
        var samplesHeld = new int[ticks];
        for (var tick = 0; tick < ticks; tick++)
        {
            widgets.Add(tick + 1);
            stock.Record(100 + tick);
            sampler.EndTick(tick);
            samplesHeld[tick] = sampler.SampleCount;
        }

        return samplesHeld;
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

    /// <summary>Closes consecutive ticks without recording anything, so every sample of them is zero.</summary>
    private static void SampleTicks(MetricSampler sampler, long firstTick, int ticks)
    {
        for (var tick = firstTick; tick < firstTick + ticks; tick++)
        {
            sampler.EndTick(tick);
        }
    }

    /// <summary>Samples consecutive ticks, adding ten times the tick's number to the counter in each.</summary>
    private static void SampleTicks(MetricSampler sampler, Counter<long> counter, long firstTick, int ticks)
    {
        for (var tick = firstTick; tick < firstTick + ticks; tick++)
        {
            counter.Add(10 * tick);
            sampler.EndTick(tick);
        }
    }

    /// <summary>A series' whole history, oldest point first.</summary>
    private static MergedSample[] HistoryOf(MetricSampler sampler, int series)
    {
        var history = new MergedSample[sampler.HistoryLength];
        for (var i = 0; i < history.Length; i++)
        {
            history[i] = sampler.GetHistoryAt(series, i);
        }

        return history;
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

    /// <summary>The greatest value a long holds, <paramref name="samples"/> times.</summary>
    private static long[] TheGreatestValue(int samples) => [.. Enumerable.Repeat(long.MaxValue, samples)];

    /// <summary>The values 1 to <paramref name="last"/>, a sample each.</summary>
    private static long[] ValuesCountingUpTo(int last) => [.. Enumerable.Range(1, last).Select(value => (long)value)];

    /// <summary>Records each value on the gauge and closes a tick of its own for it.</summary>
    private static void SampleValues(MetricSampler sampler, Gauge<long> gauge, long firstTick, long[] values)
    {
        for (var i = 0; i < values.Length; i++)
        {
            gauge.Record(values[i]);
            sampler.EndTick(firstTick + i);
        }
    }

    /// <summary>The latest sample of the series after each of the ticks the values were sampled at.</summary>
    private static long[] ValueAfterEachTick(MetricSampler sampler, Gauge<long> gauge, long[] values)
    {
        var sampled = new long[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            gauge.Record(values[i]);
            sampler.EndTick(tick: i + 1);
            sampled[i] = sampler.GetValue(series: 0, sample: sampler.SampleCount - 1);
        }

        return sampled;
    }

    /// <summary>Every merged point of every level above the samples, the oldest level and point first.</summary>
    private static List<MergedSample> MergedPointsOver(long[] values)
    {
        using var sampler = new MetricSampler(capacity: 16);
        var stock = sampler.CreateMeter("testmod").CreateGauge<long>("testmod:stock");
        SampleValues(sampler, stock, firstTick: 1, values);

        var points = new List<MergedSample>();
        for (var level = 1; level < sampler.LevelCount; level++)
        {
            for (var sample = 0; sample < sampler.SampleCountAt(level); sample++)
            {
                points.Add(sampler.GetSampleAt(level, series: 0, sample));
            }
        }

        return points;
    }

    // The whole cost of one series over a run: the sampler, its meter and instrument and every level's
    // storage. Nothing is allocated per tick, so a run of a million samples must count what a run of a
    // thousand does.
    private static long BytesOfOneSeriesOver(int samples) =>
        Allocation.Measure(warmUpRuns: 1, measuredRuns: 1, _ => SampleOneSeries(samples));

    private static void SampleOneSeries(int samples)
    {
        using var sampler = new MetricSampler(capacity: 64);
        sampler.CreateMeter("testmod").CreateCounter<long>("testmod:widgets");
        for (var tick = 0; tick < samples; tick++)
        {
            sampler.EndTick(tick);
        }
    }
}
