// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// Whether the draws come out evenly spread, in each of the directions a game draws in: along one stream, and
/// across neighbouring entity numbers, ticks and seeds. Each case counts a million draws into 256 equal
/// buckets by their top byte and compares Pearson's chi-squared statistic with both ends of the band a
/// uniform spread stays inside 998 times in 1000, so a direction whose draws are lumpier than chance allows
/// - or evener, which is what a lost mix looks like - turns that case red.
/// </summary>
/// <remarks>
/// Every input is fixed in this file and nothing is drawn from the clock, so a case passes or fails the same
/// way on every machine and in every run: a red run means the random function changed, not that the dice were
/// unkind. What the cases have teeth against, and the statistic each one measured, are in
/// work/m1-rng-ids/progress.md under T9.
/// </remarks>
[Category("Slow")]
public class RandomQualityTests
{
    private const int DrawCount = 1_000_000;
    private const int BucketCount = 256;
    private const double ExpectedInEachBucket = (double)DrawCount / BucketCount;

    /// <summary>
    /// The 99.9th and the 0.1th percentile of the chi-squared distribution with 255 degrees of freedom (256
    /// buckets, less the one degree the total takes): a uniform source lands between them in 998 runs out of
    /// 1000. The NIST handbook's table stops at 100 degrees of freedom (section 1.3.6.7.4), so both values
    /// were computed in two independent ways - a series and continued-fraction incomplete gamma, and the
    /// recurrence from the error function that only half-integer orders allow - which agree to ten digits and
    /// reproduce the two percentiles that table does carry (29.588 and 149.449). Wilson-Hilferty's
    /// approximation,
    /// what the T1 spike screened with, gives 330.554 for the upper one. Nothing here is a matter of chance
    /// at run time: every input is fixed, so each statistic is a constant that comes out the same on every
    /// machine, and a two-sided check costs no flakiness. (work/m1-rng-ids/progress.md, T9.)
    /// </summary>
    private const double HighestPassingStatistic = 330.5197436340055;

    /// <summary>
    /// The low end matters as much as the high end here: a spread far evener than chance allows means the
    /// draws are not independent of the key but a plain relabelling of it - with the mixing rounds replaced
    /// by a bijection of the counter, every direction here scores under 1, where a random function scores
    /// about 255. Measured: without this bound, losing the mix altogether leaves all five cases green
    /// (work/m1-rng-ids/progress.md, T9).
    /// </summary>
    private const double LowestPassingStatistic = 190.86704891420487;

    private const int WorstBucketsReported = 5;

    // The stream a case draws along when it is not the key that moves: an entity a world really reaches, on
    // an early tick.
    private const long OneEntity = 1_234;
    private const long OneTick = 7;

    // The chunk the fractions are drawn from carries the same number as the entity above: a fraction is the
    // top half of a word, so bucketing it by its own span is bucketing that word by its top byte, and
    // drawing it along a chunk's stream instead keeps this case from being the bits case over again and
    // puts the chunk half of the key under a uniformity check of its own.
    private const long OneChunk = 1_234;

    // The first hexadecimal digits of pi, so the seed is not a number chosen to make a case pass, and the ID
    // of the engine's own draw-heavy system.
    private static readonly WorldSeed OneSeed = new(0x243F_6A88_85A3_08D3);
    private static readonly NamespacedId DrawingSystem = new("engine:rng-draws");

    private static IEnumerable<TestCaseData> Directions()
    {
        yield return Direction(
            "one stream's successive draws",
            SuccessiveDrawBuckets,
            draw => FormattableString.Invariant($"draw {draw} of the stream"));
        yield return Direction(
            "the first draw of neighbouring entity numbers",
            NeighbouringEntityBuckets,
            entity => FormattableString.Invariant($"entity {entity}"));
        yield return Direction(
            "the first draw of neighbouring ticks",
            NeighbouringTickBuckets,
            tick => FormattableString.Invariant($"tick {tick}"));
        yield return Direction(
            "the first draw of neighbouring seeds",
            NeighbouringSeedBuckets,
            seed => FormattableString.Invariant($"seed {seed}"));
        yield return Direction(
            "one chunk stream's successive fractions below one",
            SuccessiveFractionBuckets,
            draw => FormattableString.Invariant($"fraction {draw} of the chunk's stream"));
    }

    [TestCaseSource(nameof(Directions))]
    public void Draws_AlongOneDirectionOfTheKey_SpreadEvenlyOverTheBuckets(
        string direction, Func<IEnumerable<int>> buckets, Func<int, string> describe)
    {
        var spread = Measured(buckets);

        // Printed on a pass as well as a failure: the statistic is what the record in progress.md holds, and
        // an agent reading the run's output can see how far from the limits each direction sits.
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{direction}: chi-squared {spread.Statistic:F1} over {spread.DrawsCounted} draws"));

        Assert.Multiple(() =>
        {
            Assert.That(spread.DrawsCounted, Is.EqualTo(DrawCount), "draws counted");
            Assert.That(
                spread.Statistic,
                Is.GreaterThan(LowestPassingStatistic).And.LessThan(HighestPassingStatistic),
                Report(direction, spread, describe));
        });
    }

    private static TestCaseData Direction(
        string direction, Func<IEnumerable<int>> buckets, Func<int, string> describe) =>
        new TestCaseData(direction, buckets, describe).SetArgDisplayNames(direction);

    // Successive draws of one stream are the only direction in which the fold hands the random function a
    // counter going up by one, which is the case Evensen's procedure says the weaker mixers fail (T1).
    private static IEnumerable<int> SuccessiveDrawBuckets()
    {
        var source = RandomSource.ForEntity(OneSeed, DrawingSystem, OneEntity, OneTick);
        for (var draw = 0; draw < DrawCount; draw++)
        {
            yield return TopByte(source.NextBits());
        }
    }

    // A tick of a system that draws for every entity: a million streams one entity number apart, one draw
    // from each. A game sees these draws beside each other, so a pattern between them is a pattern in the
    // world.
    private static IEnumerable<int> NeighbouringEntityBuckets()
    {
        for (var entity = 0; entity < DrawCount; entity++)
        {
            var source = RandomSource.ForEntity(OneSeed, DrawingSystem, entity, OneTick);
            yield return TopByte(source.NextBits());
        }
    }

    // One entity's own draw, tick after tick: a million ticks is about four hours of a world at 60 a second.
    private static IEnumerable<int> NeighbouringTickBuckets()
    {
        for (var tick = 0; tick < DrawCount; tick++)
        {
            var source = RandomSource.ForEntity(OneSeed, DrawingSystem, OneEntity, tick);
            yield return TopByte(source.NextBits());
        }
    }

    // The same draw of a million worlds seeded one apart, which is what a player gets who starts a new world
    // and lets the launcher count the seed up for him.
    private static IEnumerable<int> NeighbouringSeedBuckets()
    {
        for (var seed = 0; seed < DrawCount; seed++)
        {
            var source = RandomSource.ForEntity(new WorldSeed((ulong)seed), DrawingSystem, OneEntity, OneTick);
            yield return TopByte(source.NextBits());
        }
    }

    private static IEnumerable<int> SuccessiveFractionBuckets()
    {
        var source = RandomSource.ForChunk(OneSeed, DrawingSystem, OneChunk, OneTick);
        for (var draw = 0; draw < DrawCount; draw++)
        {
            // A fraction below one counts steps of 2^-32, so its 32 raw bits divide [0, 1) into the 256
            // equal buckets their top byte names.
            yield return (int)(source.NextFraction().Raw >> 24);
        }
    }

    // The bucket a 64-bit draw falls in: its top byte, so the buckets are the 256 equal slices of the span a
    // draw can land in.
    private static int TopByte(ulong draw) => (int)(draw >> 56);

    private static Spread Measured(Func<IEnumerable<int>> buckets)
    {
        var counts = new int[BucketCount];
        var firstDrawInBucket = new int[BucketCount];
        Array.Fill(firstDrawInBucket, -1);

        var drawsCounted = 0;
        foreach (var bucket in buckets())
        {
            if (counts[bucket] == 0)
            {
                firstDrawInBucket[bucket] = drawsCounted;
            }

            counts[bucket]++;
            drawsCounted++;
        }

        return new Spread(StatisticOf(counts), drawsCounted, counts, firstDrawInBucket);
    }

    // Pearson's chi-squared over the buckets: every bucket's shortfall or excess against the count a uniform
    // spread expects, squared, in units of that expected count.
    private static double StatisticOf(int[] counts)
    {
        var statistic = 0.0;
        foreach (var count in counts)
        {
            var excess = count - ExpectedInEachBucket;
            statistic += excess * excess / ExpectedInEachBucket;
        }

        return statistic;
    }

    // What a failure has to say for a reader to tell a broken mix from unlucky dice: the statistic against
    // the limit, and the buckets furthest from their expected count with the input that first landed in each.
    private static string Report(string direction, Spread spread, Func<int, string> describe)
    {
        var band = FormattableString.Invariant(
            $"{LowestPassingStatistic:F1} to {HighestPassingStatistic:F1}, where a uniform spread stays");
        var measured = FormattableString.Invariant(
            $"{direction}: chi-squared {spread.Statistic:F1}, outside {band}, over");
        var over = FormattableString.Invariant(
            $" {spread.DrawsCounted} draws in {BucketCount} buckets. The buckets furthest off:");
        var offenders = Enumerable.Range(0, BucketCount)
            .OrderByDescending(bucket => double.Abs(spread.Counts[bucket] - ExpectedInEachBucket))
            .Take(WorstBucketsReported)
            .Select(bucket => Offender(spread, bucket, describe));

        return string.Join(Environment.NewLine, offenders.Prepend(measured + over));
    }

    private static string Offender(Spread spread, int bucket, Func<int, string> describe)
    {
        var first = spread.FirstDrawInBucket[bucket];
        var from = first < 0 ? "nothing landed there" : "first from " + describe(first);

        return FormattableString.Invariant(
            $"  bucket {bucket}: {spread.Counts[bucket]} draws against {ExpectedInEachBucket:F0}, {from}");
    }

    // One direction's million draws: how many landed in each bucket, the first draw that landed in each - so
    // a failure can name an input and not only a bucket - and the statistic over the counts.
    private readonly record struct Spread(
        double Statistic, int DrawsCounted, int[] Counts, int[] FirstDrawInBucket);
}
