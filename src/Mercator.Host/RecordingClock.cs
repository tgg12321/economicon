// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Host;

/// <summary>
/// Time that moves only with the frames <see cref="GameHost.RecordFrames"/> draws. A simulation started with it
/// runs no tick by itself: each frame runs the ticks its own time calls for.
/// </summary>
public sealed class RecordingClock : TimeProvider
{
    private long _ticks;

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>How much of the recording has gone by.</summary>
    public TimeSpan Time => new(Volatile.Read(ref _ticks));

    /// <inheritdoc/>
    public override long GetTimestamp() => Volatile.Read(ref _ticks);

    /// <summary>The first day of 2000 and the time recorded since, so that no run shows the day it was made.</summary>
    public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero) + Time;

    internal void MoveTo(TimeSpan time) => Volatile.Write(ref _ticks, time.Ticks);
}
