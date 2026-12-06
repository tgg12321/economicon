// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// One metric's value for the tick in progress and its samples of earlier ticks. A counter's sample is the sum
/// of what was added during the tick; a gauge's is the last value recorded in or before it.
/// </summary>
internal sealed class MetricSeries(string name, bool isCounter, int capacity)
{
    private readonly long[] _samples = new long[capacity];
    private long _pending;

    public string Name => name;

    public long this[int slot] => _samples[slot];

    // Tier L: a sum that does not fit fails at the call that overflowed it, it never wraps.
    public void Record(long value) => _pending = isCounter ? checked(_pending + value) : value;

    public void Sample(int slot)
    {
        _samples[slot] = _pending;
        if (isCounter)
        {
            _pending = 0;
        }
    }
}
