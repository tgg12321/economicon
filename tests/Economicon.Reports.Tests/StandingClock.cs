// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports.Tests;

/// <summary>
/// A clock stopped at one moment, so two reports written one after the other are stamped with the same
/// second - which is what two crashes close together do on a real clock.
/// </summary>
internal sealed class StandingClock(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}
