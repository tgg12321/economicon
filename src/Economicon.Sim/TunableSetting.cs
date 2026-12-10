// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One of a world's tunables as a host or an agent reads it off the world
/// (<see cref="World.GetTunable"/>): what it was registered as and what it is set to now.
/// </summary>
/// <param name="Id">The tunable's stable identity, <c>pack:name</c>.</param>
/// <param name="Type">Which of the two types its value is.</param>
/// <param name="Minimum">
/// The lowest value a set may give it, as the <see cref="long"/> bits of its type: a
/// <see cref="TunableValueType.Fixed"/> tunable's numbers are <see cref="Fixed64.Raw"/> values, which
/// <see cref="Fixed64.FromRaw"/> turns back into the value.
/// </param>
/// <param name="Maximum">The highest value a set may give it, in the same form.</param>
/// <param name="Value">What it is set to now, in the same form.</param>
public readonly record struct TunableSetting(
    NamespacedId Id, TunableValueType Type, long Minimum, long Maximum, long Value);
