// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a tunable's value is: one of the two types a world's stores hold, so a tunable's value is hashed in
/// the trail like any other state (design section 9). A <see cref="SetTunable"/> carries the type of the
/// value it brings, and a set whose type is not the tunable's is refused
/// (<see cref="Tunables.WrongType"/>) rather than read as the other type's bits.
/// </summary>
public enum TunableValueType
{
    /// <summary>No type: what a payload that names none carries, which no tunable has.</summary>
    None,

    /// <summary>A whole number, <see cref="long"/>: a count, a limit, a number of ticks.</summary>
    Whole,

    /// <summary>A <see cref="Fixed64"/>: a price, a rate or a ratio.</summary>
    Fixed,
}
