// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>A time source that stands still until the test moves it, so a test owns every reading.</summary>
internal sealed class FakeTime : TimeProvider
{
    internal long Timestamp { get; set; }

    /// <summary>
    /// What a reading moves the clock on by, so a test can have time pass without a system moving it.
    /// </summary>
    internal long Step { get; init; }

    /// <summary>Timestamp units per second.</summary>
    internal long Frequency { get; init; } = 1_000_000;

    public override long TimestampFrequency => Frequency;

    public override long GetTimestamp()
    {
        var now = Timestamp;
        Timestamp = now + Step;
        return now;
    }
}
