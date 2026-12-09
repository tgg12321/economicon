// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The one number a world's randomness grows from, handed in by whoever builds the world. It has its own type
/// because a seed, a tick and an entity number are all 64-bit numbers: passing one where another belongs would
/// change every draw in the world and no test of a single draw would see it.
/// </summary>
public readonly struct WorldSeed
{
    /// <summary>The world's seed.</summary>
    public WorldSeed(ulong value) => Value = value;

    /// <summary>The seed as the number it is, so whoever built the world can read it back and log it.</summary>
    public ulong Value { get; }
}
