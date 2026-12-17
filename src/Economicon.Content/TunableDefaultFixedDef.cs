// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// The value a <see cref="Fixed64"/> tunable starts at, as a def of the game's base pack: the tunable's
/// <c>pack:name</c> and the price, rate or ratio to give it. The Fixed64 twin of
/// <see cref="TunableDefaultWholeDef"/>, which says why the kind of value is the def type and not a field.
/// </summary>
internal sealed record TunableDefaultFixedDef
{
    /// <summary>The <c>pack:name</c> of the tunable this def gives a starting value to.</summary>
    public required string Tunable { get; init; }

    /// <summary>The value it starts at, which must be inside the range its module registered.</summary>
    public required Fixed64 Value { get; init; }
}
