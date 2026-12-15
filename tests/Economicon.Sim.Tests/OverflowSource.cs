// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// The three kinds of arithmetic a tier L system holds its numbers in, each of which fails rather than wraps
/// when its result leaves the range (docs/design, section 5): what <see cref="Overflowing"/> overflows with,
/// so one test covers every source a tick's overflow can come from.
/// </summary>
public enum OverflowSource
{
    /// <summary>A <see cref="Economicon.Core.Fixed64"/> operation: a price, a rate or a ratio.</summary>
    Fixed64Arithmetic,

    /// <summary>One of <see cref="Economicon.Core.DMath"/>'s money helpers: a count or an amount.</summary>
    MoneyHelper,

    /// <summary>Plain <c>checked</c> <see cref="long"/> arithmetic.</summary>
    CheckedLong,
}
