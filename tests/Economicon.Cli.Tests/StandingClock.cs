// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// A clock that stands still: every timestamp is the same, so whatever is measured by it takes no time at
/// all. A test that runs real work, whose time is not what it is about, hands this in.
/// </summary>
internal sealed class StandingClock : TimeProvider
{
    public override long GetTimestamp() => 0;
}
