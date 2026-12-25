// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio;

/// <summary>
/// A volume bus of one content load. The number is the bus's place in that load's buses, so a bus means
/// nothing to another load and is found again by ID (<see cref="Buses.Find"/>) rather than kept across one.
/// <see langword="default"/> is no bus at all: a voice on no bus plays at its own volume, with nothing above
/// it to turn down.
/// </summary>
public readonly record struct Bus(int Number)
{
    /// <summary>Whether this handle names a bus at all.</summary>
    public bool Exists => Number > 0;
}
