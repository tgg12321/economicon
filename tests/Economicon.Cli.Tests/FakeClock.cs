// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>A clock whose date stands still and whose timestamp is a microsecond later each time it is read.</summary>
internal sealed class FakeClock(DateTimeOffset utcNow) : TimeProvider
{
    private long _timestamp;

    public override long TimestampFrequency => 1_000_000;

    public override DateTimeOffset GetUtcNow() => utcNow;

    public override long GetTimestamp() => _timestamp++;

    /// <summary>Moves the timestamp on, as time passing between two readings does.</summary>
    public void Advance(long microseconds) => _timestamp += microseconds;
}
