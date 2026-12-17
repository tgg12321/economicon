// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// What the eight bytes of a value held in a world's state mean, which is what tells a reader how to print
/// them. Every column of a table store, and every field of a component, is one of these.
/// </summary>
public enum StoredValueKind
{
    /// <summary>
    /// A count, a quantity of money, a tick: anything held as a <see cref="long"/>. Named for the numbers and
    /// not for the C# type, which the naming rules do not allow in an identifier.
    /// </summary>
    WholeNumber,

    /// <summary>A price, a rate or a ratio, held as a <see cref="Fixed64"/>.</summary>
    ExactFraction,

    /// <summary>
    /// A reference to content, held as the dense ID a load gave the def. The number means nothing outside the
    /// run that assigned it (moddability rule, "Stable, namespaced identity"): what maps it back to
    /// <c>pack:name</c> is the ID table a snapshot carries.
    /// </summary>
    ContentReference,

    /// <summary>
    /// The ID of an entity, held as the slot and reuse counter <see cref="EntityId"/> packs into eight bytes.
    /// Like a dense content ID it means nothing outside its run: a slot is only an entity while the counter
    /// that came with it is the one the allocator still holds.
    /// </summary>
    EntityReference,

    /// <summary>A whole number held as a <see cref="ulong"/>, including values above <see cref="long.MaxValue"/>.</summary>
    UnsignedWholeNumber,

    /// <summary>
    /// A decimal number held in eight bytes, as the IEEE 754 binary64 form (C#'s wider decimal type). Only a
    /// store of the authority tier holds one: its arithmetic gives the same answer on one machine, not on
    /// every machine (determinism rule, "Tier A").
    /// </summary>
    Binary64,

    /// <summary>
    /// A decimal number held in four bytes, as the IEEE 754 binary32 form (C#'s narrower decimal type), and
    /// widened to eight by the four zero bytes above it.
    /// </summary>
    Binary32,
}
