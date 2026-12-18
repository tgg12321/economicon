// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.HotReload.Tests;

/// <summary>A time source that stands still until the test moves it.</summary>
internal sealed class FakeTime : TimeProvider
{
    /// <summary>Timestamp units per second: microseconds, so a window in milliseconds is a round number.</summary>
    private const long MicrosecondsPerSecond = 1_000_000;

    private long _timestamp;

    public override long TimestampFrequency => MicrosecondsPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref _timestamp);

    /// <summary>Moves the clock on, the way time passing between two watcher events would.</summary>
    public void Advance(TimeSpan by) =>
        Interlocked.Add(ref _timestamp, (long)(by.TotalSeconds * MicrosecondsPerSecond));
}
