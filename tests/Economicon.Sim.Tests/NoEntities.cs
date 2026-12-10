// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// What every world's own store of its entity IDs looks like in a world that never spawned an entity: the
/// entry a test of any world's hash trail finds beside the stores its modules registered.
/// </summary>
internal static class NoEntities
{
    /// <summary>The ID of the store, the same in every world.</summary>
    internal static NamespacedId StoreId { get; } = new("engine:entity-ids");

    /// <summary>
    /// The store's hash while no ID was ever handed out: of a store built for the comparison, so no hash is
    /// copied into a test from the code it tests.
    /// </summary>
    internal static ulong Hash() => new EntityIdStore(new EntityIdAllocator(WorldHost.MaximumLiveEntityIds)).Hash();
}