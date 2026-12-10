// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// One metric's value since its last sample and its samples before that. A counter's sample is the sum of
/// what was added since the sample before; a gauge's is the last value recorded.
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
