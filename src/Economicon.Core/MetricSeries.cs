// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// One metric's value since its last sample, its samples before that, and the merged levels the samples
/// older than the ring go into. A counter's sample is the sum of what was added since the sample before; a
/// gauge's is the last value recorded.
/// </summary>
internal sealed class MetricSeries
{
    private readonly string _name;
    private readonly bool _isCounter;
    private readonly long[] _samples;
    private readonly MergedValues[] _merged;
    private long _pending;

    public MetricSeries(string name, bool isCounter, int capacity, int mergedLevels)
    {
        _name = name;
        _isCounter = isCounter;
        _samples = new long[capacity];
        _merged = new MergedValues[mergedLevels];
        for (var level = 0; level < _merged.Length; level++)
        {
            _merged[level] = new MergedValues(capacity);
        }
    }

    public string Name => _name;

    public long this[int slot] => _samples[slot];

    // Tier L: a sum that does not fit fails at the call that overflowed it, it never wraps.
    public void Record(long value) => _pending = _isCounter ? checked(_pending + value) : value;

    /// <summary>
    /// Writes this sample into <paramref name="slot"/> and merges it upwards: the sample joins the point
    /// level 1 is merging, and each of the <paramref name="levelsClosing"/> levels whose point is complete
    /// writes it to its own slot and joins the level above with it.
    /// </summary>
    public void Sample(int slot, int levelsClosing, ReadOnlySpan<int> closingSlots)
    {
        var value = _pending;
        _samples[slot] = value;
        if (_isCounter)
        {
            _pending = 0;
        }

        _merged[0].Fold(value, value, value);
        for (var level = 0; level < levelsClosing; level++)
        {
            var (least, greatest, sum) = _merged[level].Close(closingSlots[level]);
            if (level + 1 < _merged.Length)
            {
                _merged[level + 1].Fold(least, greatest, sum);
            }
        }
    }

    public (long Least, long Greatest, Int128 Sum) MergedAt(int level, int slot) => _merged[level].At(slot);
}
