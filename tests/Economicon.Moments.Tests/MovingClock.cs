// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Moments.Tests;

/// <summary>
/// A monotonic clock a test moves by hand, so how long the note box's last word stands is read exactly and
/// no test waits out a real second.
/// </summary>
internal sealed class MovingClock : TimeProvider
{
    private long _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _ticks;

    /// <summary>Moves the clock on by <paramref name="by"/>.</summary>
    internal void Move(TimeSpan by) => _ticks += by.Ticks;
}
