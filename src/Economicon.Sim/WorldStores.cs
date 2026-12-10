// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The stores of one world, in ordinal ID order whatever order the modules registered them in. Built once at
/// world build and never changed, so a store is found by binary search over an array: no dictionary, and no
/// order that could differ between two machines.
/// </summary>
internal sealed class WorldStores
{
    private readonly NamespacedId[] _ids;
    private readonly TableStore[] _stores;

    private WorldStores(NamespacedId[] ids, TableStore[] stores)
    {
        _ids = ids;
        _stores = stores;
    }

    /// <summary>Every store of the world, in ordinal ID order.</summary>
    internal ReadOnlySpan<TableStore> All => _stores;

    /// <summary>The store registered under <paramref name="id"/>, or null when there is none.</summary>
    internal TableStore? Find(NamespacedId id)
    {
        var at = Array.BinarySearch(_ids, id);
        return at < 0 ? null : _stores[at];
    }

    /// <summary>The stores the modules registered, each under its own ID.</summary>
    /// <exception cref="WorldLoadException">Two stores share an ID.</exception>
    internal static WorldStores Of(IReadOnlyList<StoreRegistration> registered)
    {
        var ids = new NamespacedId[registered.Count];
        var byId = new StoreRegistration[registered.Count];
        for (var i = 0; i < registered.Count; i++)
        {
            ids[i] = registered[i].Store.Id;
            byId[i] = registered[i];
        }

        // Sorted, so two stores sharing an ID land next to each other.
        Array.Sort(ids, byId);
        var stores = new TableStore[byId.Length];
        for (var i = 0; i < byId.Length; i++)
        {
            if (i > 0 && ids[i] == ids[i - 1])
            {
                // The two modules in ID order: equal IDs sort in either order, and what a host prints may not
                // depend on which module happened to register first.
                var left = byId[i - 1].Module;
                var right = byId[i].Module;
                throw new WorldLoadException(
                    $"Two stores have the store ID '{ids[i]}': one from module " +
                    $"'{(left <= right ? left : right)}' and one from module " +
                    $"'{(left <= right ? right : left)}'.");
            }

            stores[i] = byId[i].Store;
        }

        return new WorldStores(ids, stores);
    }
}
