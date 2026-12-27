// SPDX-License-Identifier: AGPL-3.0-only

namespace TestMod.Presentation.Tests;

/// <summary>
/// A clock whose time never passes, so a host's simulation never paces a tick of its own: every tick a
/// fixture over this clock sees is one it asked for by stepping, and the warmth the mod's floor publishes is
/// the mod's own arithmetic for exactly those ticks. Stepping does not read the clock.
/// </summary>
internal sealed class AClockThatStandsStill : TimeProvider
{
    public override long TimestampFrequency => 1000;

    public override long GetTimestamp() => 0;
}
