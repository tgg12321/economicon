// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Economicon.Cli;

/// <summary>
/// The times one thing took, tick after tick, kept as a fixed set of buckets: what a report reads a median,
/// a 99th percentile and a maximum off. A run of any length costs the same memory and a reading costs no
/// allocation, which is what a report written while a world ticks needs (progress.md, T2).
/// </summary>
/// <remarks>
/// The buckets are log-linear, as a latency histogram's are: the times under
/// <see cref="ReadingsKeptExactly"/> nanoseconds each have a bucket to themselves, and above that each power
/// of two is split into <see cref="ReadingsKeptExactly"/> buckets of its own width, so a bucket is never
/// wider than one part in <see cref="ReadingsKeptExactly"/> of the times in it. A percentile is the longest
/// time its bucket holds, so a reported time is never under the real one and never more than that one part
/// over it. The maximum is kept as it was measured.
/// </remarks>
internal sealed class TickTimes
{
    /// <summary>
    /// How many buckets each power of two above the exact ones is split into, which is also the first time
    /// that is not kept exactly: the precision every percentile is given to, one part in this many.
    /// </summary>
    private const int ReadingsKeptExactly = 128;

    private const int ReadingBits = 7;

    // The highest bit a positive long has, and so the widest a bucket is ever shifted by.
    private const int WidestShift = 62 - ReadingBits;

    // Every bucket a positive long can fall in: one run of buckets for the exact readings, and one more for
    // each power of two from 2^7 up to the highest a long holds.
    private const int BucketCount = (WidestShift + 2) * ReadingsKeptExactly;

    private readonly long[] _readings = new long[BucketCount];

    /// <summary>How many readings have been added.</summary>
    public long Count { get; private set; }

    /// <summary>The longest reading added, as it was measured; 0 when none was.</summary>
    public long MaximumNanoseconds { get; private set; }

    /// <summary>Adds one reading, in nanoseconds.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The reading is negative: a clock cannot go backwards, so a negative span is a bug in whoever measured
    /// it and not a time.
    /// </exception>
    public void Add(long nanoseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nanoseconds);

        _readings[BucketOf(nanoseconds)]++;
        Count++;
        if (nanoseconds > MaximumNanoseconds)
        {
            MaximumNanoseconds = nanoseconds;
        }
    }

    /// <summary>
    /// Adds every reading of <paramref name="other"/>, so a sweep's own times are every tick of every world
    /// it ran without keeping a reading of its own per tick.
    /// </summary>
    public void AddAll(TickTimes other)
    {
        ArgumentNullException.ThrowIfNull(other);

        for (var bucket = 0; bucket < _readings.Length; bucket++)
        {
            _readings[bucket] += other._readings[bucket];
        }

        Count += other.Count;
        if (other.MaximumNanoseconds > MaximumNanoseconds)
        {
            MaximumNanoseconds = other.MaximumNanoseconds;
        }
    }

    /// <summary>
    /// The reading at <paramref name="percent"/> by nearest rank, the rule the benchmark's own percentiles
    /// use (<see cref="ScenarioMeasurement.AtPercent"/>): the longest time the bucket holds that the rank
    /// falls in, so the number is never under the real one. 0 when nothing was added.
    /// </summary>
    public long AtPercent(int percent)
    {
        if (Count == 0)
        {
            return 0;
        }

        var rank = ScenarioMeasurement.RankAtPercent(Count, percent);
        var below = 0L;
        for (var bucket = 0; bucket < _readings.Length; bucket++)
        {
            below += _readings[bucket];
            if (below > rank)
            {
                // Never over the slowest reading: the top of its bucket is above it by up to one part.
                var longest = LongestOf(bucket);
                return longest < MaximumNanoseconds ? longest : MaximumNanoseconds;
            }
        }

        return MaximumNanoseconds;
    }

    private static int BucketOf(long nanoseconds)
    {
        if (nanoseconds < ReadingsKeptExactly)
        {
            return (int)nanoseconds;
        }

        var shift = (63 - BitOperations.LeadingZeroCount((ulong)nanoseconds)) - ReadingBits;
        return ((shift + 1) * ReadingsKeptExactly) + (int)((nanoseconds >> shift) - ReadingsKeptExactly);
    }

    // The longest reading the bucket holds: the bucket itself where each holds one reading, and otherwise
    // the last of the width that power of two was split into.
    private static long LongestOf(int bucket)
    {
        if (bucket < ReadingsKeptExactly)
        {
            return bucket;
        }

        var shift = (bucket / ReadingsKeptExactly) - 1;
        var within = (bucket % ReadingsKeptExactly) + ReadingsKeptExactly;
        return (((long)within + 1) << shift) - 1;
    }
}
