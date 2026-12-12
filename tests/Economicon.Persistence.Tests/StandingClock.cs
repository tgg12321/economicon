// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence.Tests;

/// <summary>A clock that stands still, so what a world's ticks do never depends on the time they took.</summary>
internal sealed class StandingClock : TimeProvider
{
    public override long TimestampFrequency => 1_000_000;

    public override long GetTimestamp() => 0;
}
