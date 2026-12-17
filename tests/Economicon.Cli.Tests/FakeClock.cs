// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// A clock whose date stands still and whose timestamp is <paramref name="microsecondsPerReading"/> later
/// each time it is read. Nought per reading makes a clock that stands still altogether, for a test that pins
/// output a measured span is printed in: however many times the code under test reads it, no time passes.
/// </summary>
internal sealed class FakeClock(DateTimeOffset utcNow, long microsecondsPerReading = 1) : TimeProvider
{
    private long _timestamp;

    public override long TimestampFrequency => 1_000_000;

    public override DateTimeOffset GetUtcNow() => utcNow;

    public override long GetTimestamp()
    {
        var reading = _timestamp;
        _timestamp += microsecondsPerReading;
        return reading;
    }

    /// <summary>Moves the timestamp on, as time passing between two readings does.</summary>
    public void Advance(long microseconds) => _timestamp += microseconds;
}
