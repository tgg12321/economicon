// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>A time source that stands still until the test moves it, so a test owns every reading.</summary>
internal sealed class FakeTime : TimeProvider
{
    internal long Timestamp { get; set; }

    /// <summary>Timestamp units per second.</summary>
    internal long Frequency { get; init; } = 1_000_000;

    public override long TimestampFrequency => Frequency;

    public override long GetTimestamp() => Timestamp;
}
