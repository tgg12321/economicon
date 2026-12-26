// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// How a reader walks one series of a <see cref="MetricSampler"/> from end to end: the merged points
/// older than its samples, and its samples after them. In a file of its own, as the answer that writes it
/// is (Economicon.Sim, WorldStateJson.Series.cs).
/// </summary>
public sealed partial class MetricSampler
{
    /// <summary>
    /// How many samples a series' whole history holds: the samples themselves, and from every merged level
    /// above them the points older than the level below it reaches back to. A walk over the history reads
    /// each tick the sampler still knows of at most once, so a reader of one page after another sees the
    /// series from its oldest merged point to its latest sample.
    /// </summary>
    public int HistoryLength
    {
        get
        {
            Span<int> points = stackalloc int[MergedLevels + 1];

            return TheHistoryLength(points);
        }
    }

    /// <summary>
    /// The sample at <paramref name="sample"/> of a series' whole history, oldest first: the coarsest
    /// level's oldest points come first, then each finer level's, and the series' own samples last. Where a
    /// level's oldest point is not as old as the level above it reaches, the ticks between them are in no
    /// sample of the history, which the spans of the two samples either side of the gap say.
    /// </summary>
    public MergedSample GetHistoryAt(int series, int sample)
    {
        Span<int> points = stackalloc int[MergedLevels + 1];
        var length = TheHistoryLength(points);
        ArgumentOutOfRangeException.ThrowIfNegative(sample);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sample, length);

        var left = sample;
        for (var level = MergedLevels; level > 0; level--)
        {
            if (left < points[level])
            {
                return GetSampleAt(level, series, left);
            }

            left -= points[level];
        }

        return GetSampleAt(level: 0, series, left);
    }

    // How many samples of each level a history reads, and how many in all. Level 0 reads every sample held;
    // a level above it reads only the points that end before the level below reaches back to, so the
    // history covers a tick at most once. A level's points run oldest first and so do the ticks they
    // cover, so the points a history reads are the oldest of them.
    private int TheHistoryLength(Span<int> points)
    {
        points[0] = SampleCount;
        var reachesBackTo = SampleCount > 0 ? GetTick(0) : long.MaxValue;
        var length = points[0];
        for (var level = 1; level < points.Length; level++)
        {
            var older = PointsEndingBefore(level - 1, reachesBackTo);
            points[level] = older;
            length += older;
            if (older > 0)
            {
                reachesBackTo = _spans[level - 1].At(PointSlotOf(level - 1, 0)).FirstTick;
            }
        }

        return length;
    }

    // How many of a merged level's points end before a tick, found by halving: the level's points run
    // oldest first, so the ones that end before it are the first of them.
    private int PointsEndingBefore(int merged, long tick)
    {
        var low = 0;
        var high = SampleCountAt(merged + 1);
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (_spans[merged].At(PointSlotOf(merged, middle)).LastTick < tick)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }
}
