// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// What every world's own store of its entity IDs looks like in a world that never spawned an entity: the
/// store hash a report of any such world carries beside the stores its modules registered.
/// </summary>
internal static class NoEntities
{
    /// <summary>The ID of the store, the same in every world.</summary>
    internal const string StoreId = "engine:entity-ids";

    /// <summary>
    /// The store's hash while no ID was ever handed out: xxHash3 (64 bits, seed 0) of the 16 bytes of its
    /// form, the version 1 and two zero counts, computed by the package in a scratch program
    /// (work/m1-entities/progress.md, T6). Economicon.Sim.Tests holds the store to those bytes.
    /// </summary>
    internal const ulong Hash = 0x26F2A1148CF52011;

    /// <summary>
    /// The final state hash of a world whose only store it is: xxHash3 of that hash as eight little-endian
    /// bytes, computed the same way.
    /// </summary>
    internal const ulong FinalStateHashOfAWorldWithNoOtherStore = 0xE4F564B215F1AB88;
}