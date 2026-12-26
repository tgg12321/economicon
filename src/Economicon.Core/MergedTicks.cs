// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The ticks each point of one merged level covers: the span of the point the level is still merging, and
/// the span of each point it holds. Every series of a sampler is sampled at the same ticks and merged at the
/// same points, so a sampler keeps one of these a level rather than one a series.
/// </summary>
internal sealed class MergedTicks(int capacity)
{
    private readonly long[] _firstTick = new long[capacity];
    private readonly long[] _lastTick = new long[capacity];
    private long _openFirstTick;
    private long _openLastTick;
    private bool _merging;

    /// <summary>Takes a sample's tick, or the span of a point of the level below, into the open span.</summary>
    public void Fold(long firstTick, long lastTick)
    {
        if (!_merging)
        {
            _openFirstTick = firstTick;
            _merging = true;
        }

        _openLastTick = lastTick;
    }

    /// <summary>
    /// Writes the span the level was merging into <paramref name="slot"/>, gives it back for the level above
    /// to merge, and begins the next span.
    /// </summary>
    public (long FirstTick, long LastTick) Close(int slot)
    {
        _firstTick[slot] = _openFirstTick;
        _lastTick[slot] = _openLastTick;
        _merging = false;
        return (_openFirstTick, _openLastTick);
    }

    public (long FirstTick, long LastTick) At(int slot) => (_firstTick[slot], _lastTick[slot]);
}
