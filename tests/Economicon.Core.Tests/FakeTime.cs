// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Tests;

/// <summary>A time source that stands still until the test moves it.</summary>
internal sealed class FakeTime : TimeProvider
{
    private int _reads;

    public long Timestamp { get; set; }

    /// <summary>Timestamp units per second.</summary>
    public long Frequency { get; init; } = 1_000_000;

    public override long TimestampFrequency => Frequency;

    /// <summary>How many times the time was read, by any thread.</summary>
    public int Reads => _reads;

    public override long GetTimestamp()
    {
        Interlocked.Increment(ref _reads);
        return Timestamp;
    }
}
