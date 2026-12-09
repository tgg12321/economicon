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
    private readonly IWorldStore[] _stores;

    private WorldStores(NamespacedId[] ids, IWorldStore[] stores)
    {
        _ids = ids;
        _stores = stores;
    }

    /// <summary>Every store of the world, in ordinal ID order.</summary>
    internal ReadOnlySpan<IWorldStore> All => _stores;

    /// <summary>The store registered under <paramref name="id"/>, or null when there is none.</summary>
    internal IWorldStore? Find(NamespacedId id)
    {
        var at = Array.BinarySearch(_ids, id);
        return at < 0 ? null : _stores[at];
    }

    /// <summary>
    /// The stores the modules registered, each under its own ID. An entity component is a store too (design
    /// section 4.3), so <paramref name="components"/> share the one ID space; until they are held here with
    /// the tables, they are only checked against them.
    /// </summary>
    /// <exception cref="WorldLoadException">Two stores share an ID.</exception>
    internal static WorldStores Of(IReadOnlyList<StoreRegistration> registered, IReadOnlyList<Component> components)
    {
        RefuseAnIdTwoStoresHave(registered, components);

        var ids = new NamespacedId[registered.Count];
        var stores = new IWorldStore[registered.Count];
        for (var i = 0; i < registered.Count; i++)
        {
            ids[i] = registered[i].Store.Id;
            stores[i] = registered[i].Store;
        }

        Array.Sort(ids, stores);
        return new WorldStores(ids, stores);
    }

    private static void RefuseAnIdTwoStoresHave(
        IReadOnlyList<StoreRegistration> tables, IReadOnlyList<Component> components)
    {
        var ids = new NamespacedId[tables.Count + components.Count];
        var modules = new NamespacedId[ids.Length];
        for (var i = 0; i < tables.Count; i++)
        {
            ids[i] = tables[i].Store.Id;
            modules[i] = tables[i].Module;
        }

        for (var i = 0; i < components.Count; i++)
        {
            ids[tables.Count + i] = components[i].Id;
            modules[tables.Count + i] = components[i].Module;
        }

        // Sorted, so two stores sharing an ID land next to each other.
        Array.Sort(ids, modules);
        for (var i = 1; i < ids.Length; i++)
        {
            if (ids[i] == ids[i - 1])
            {
                // The two modules in ID order: equal IDs sort in either order, and what a host prints may not
                // depend on which module happened to register first.
                var left = modules[i - 1];
                var right = modules[i];
                throw new WorldLoadException(
                    $"Two stores have the store ID '{ids[i]}': one from module " +
                    $"'{(left <= right ? left : right)}' and one from module " +
                    $"'{(left <= right ? right : left)}'.");
            }
        }
    }
}
