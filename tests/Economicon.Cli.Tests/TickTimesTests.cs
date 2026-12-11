// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The times a report reads its median, 99th percentile and maximum off: a fixed set of buckets, so a run of
/// any length costs the same memory and a reading costs no allocation. The rank is the benchmark's own
/// nearest rank; what a bucket gives back is the longest time that falls in it, so a report never says a
/// tick was faster than it was.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class TickTimesTests
{
    // The widest a bucket is, as a share of the times in it: the precision every percentile is given to.
    private const int PartsInAReading = 128;

    // Nearest rank over the hundred readings 1 to 100, the rule the benchmark's percentiles follow: the
    // shortest time that at least that share of them kept to, which is 50 and 99 and never an average.
    [Test]
    public void AtPercent_OverReadingsEachOfItsOwnBucket_IsTheRankTheBenchmarkTakes()
    {
        var times = new TickTimes();
        for (var reading = 1; reading <= 100; reading++)
        {
            // Under the first bucket's width, so every reading has a bucket to itself and nothing is rounded.
            times.Add(reading);
        }

        Assert.That((times.AtPercent(50), times.AtPercent(99)), Is.EqualTo((50L, 99L)));
    }

    // The slowest tick is what a hitch is judged by, so it is kept as it was measured and never rounded.
    [TestCase(1L)]
    [TestCase(1_000_000L)]
    [TestCase(9_999_999_999L)]
    [TestCase(long.MaxValue)]
    public void MaximumNanoseconds_OfAReadingTooLargeForAnExactBucket_IsThatReadingItself(long reading)
    {
        var times = new TickTimes();

        times.Add(1);
        times.Add(reading);

        Assert.That(times.MaximumNanoseconds, Is.EqualTo(reading));
    }

    [TestCase(200L)]
    [TestCase(1_000_000L)]
    [TestCase(13_900_000L)]
    [TestCase(9_999_999_999L)]
    public void AtPercent_OverOneReadingPastTheExactBuckets_IsItOrAtMostOnePartIn128Over(long reading)
    {
        var times = new TickTimes();

        times.Add(reading);

        Assert.That(times.AtPercent(50), Is.InRange(reading, reading + (reading / PartsInAReading)));
    }

    [Test]
    public void Count_IsHowManyReadingsWereAdded()
    {
        var times = new TickTimes();

        times.Add(1);
        times.Add(1);
        times.Add(500_000);

        Assert.That(times.Count, Is.EqualTo(3));
    }

    // A world that never ran holds no time for its systems, and nothing is the median of nothing.
    [Test]
    public void AtPercent_WithNoReadings_IsZero()
    {
        var times = new TickTimes();

        Assert.That((times.AtPercent(50), times.MaximumNanoseconds, times.Count), Is.EqualTo((0L, 0L, 0L)));
    }

    // A clock cannot go backwards, so a negative span is a bug in whoever measured it and not a time.
    [Test]
    public void Add_OfANegativeTime_Throws()
    {
        var times = new TickTimes();

        Assert.That(() => times.Add(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    // Every tick of a run adds one reading, so a reading may not allocate.
    [Test]
    public void Add_AfterWarmUp_AllocatesNothing()
    {
        var times = new TickTimes();

        var bytes = Allocation.Measure(warmUpRuns: 8, measuredRuns: 1_000, run => times.Add(run * 1_000L));

        Assert.That(bytes, Is.Zero);
    }

    // However long the run, the buckets are the same memory: this is what a report of a million ticks rests on.
    [Test]
    public void Add_OverManyMoreReadingsThanBuckets_StillAnswersEveryPercentile()
    {
        var times = new TickTimes();
        for (var reading = 0; reading < 100_000; reading++)
        {
            times.Add(1_000_000 + reading);
        }

        Assert.Multiple(() =>
        {
            Assert.That(times.Count, Is.EqualTo(100_000));
            Assert.That(times.MaximumNanoseconds, Is.EqualTo(1_099_999));
            Assert.That(times.AtPercent(99), Is.InRange(1_098_999L, 1_099_999L + (1_099_999L / PartsInAReading)));
        });
    }
}
