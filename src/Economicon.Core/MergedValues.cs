// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// One merged level of one metric series: the point the level is still merging, and the least, greatest and
/// sum of each point it holds. The sum and not the average, so a point of the level above is the samples
/// themselves merged again and not an average of averages, which rounding would have moved. The sum is an
/// Int128 because a sample is any long a gauge was recorded at: ten samples of half of long.MaxValue, which
/// an idle game's coins reach, would not fit in a long, and a series must not refuse a value it was given.
/// A thousand samples sum to under 2^73, so no merge of three levels can overflow one.
/// </summary>
internal sealed class MergedValues(int capacity)
{
    private readonly long[] _least = new long[capacity];
    private readonly long[] _greatest = new long[capacity];
    private readonly Int128[] _sum = new Int128[capacity];
    private long _openLeast;
    private long _openGreatest;
    private Int128 _openSum;
    private bool _merging;

    /// <summary>Takes a sample, or a point of the level below, into the point this level is merging.</summary>
    public void Fold(long least, long greatest, Int128 sum)
    {
        if (!_merging)
        {
            _openLeast = least;
            _openGreatest = greatest;
            _openSum = sum;
            _merging = true;
            return;
        }

        _openLeast = long.Min(_openLeast, least);
        _openGreatest = long.Max(_openGreatest, greatest);

        // Tier L: a sum that does not fit fails at the tick that overflowed it, it never wraps.
        _openSum = checked(_openSum + sum);
    }

    /// <summary>
    /// Writes the point the level was merging into <paramref name="slot"/>, gives it back for the level
    /// above to merge, and begins the next point.
    /// </summary>
    public (long Least, long Greatest, Int128 Sum) Close(int slot)
    {
        _least[slot] = _openLeast;
        _greatest[slot] = _openGreatest;
        _sum[slot] = _openSum;
        _merging = false;
        return (_openLeast, _openGreatest, _openSum);
    }

    public (long Least, long Greatest, Int128 Sum) At(int slot) => (_least[slot], _greatest[slot], _sum[slot]);
}
