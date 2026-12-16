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
        OfDecimalNumbers = DecimalOnesOf(ids, stores);
    }

    /// <summary>
    /// The stores that hold decimal numbers, in the same ordinal ID order, collected once here so the world
    /// answers for them without walking its stores again.
    /// </summary>
    internal NamespacedId[] OfDecimalNumbers { get; }

    /// <summary>Every store of the world, in ordinal ID order.</summary>
    internal ReadOnlySpan<IWorldStore> All => _stores;

    /// <summary>The place the store with <paramref name="id"/> is held at, negative when no store has it.</summary>
    internal int OrderOf(NamespacedId id) => Array.BinarySearch(_ids, id);

    /// <summary>The store registered under <paramref name="id"/>, or null when there is none.</summary>
    internal IWorldStore? Find(NamespacedId id)
    {
        var at = OrderOf(id);
        return at < 0 ? null : _stores[at];
    }

    /// <summary>
    /// The stores <paramref name="ids"/> names, resolved once at world build for the system or action
    /// (<paramref name="kind"/>, <paramref name="owner"/> of module <paramref name="module"/>) that declared
    /// it <paramref name="access"/> them ("reads" or "writes").
    /// </summary>
    /// <exception cref="WorldLoadException">One of them is a store no module registered.</exception>
    internal IWorldStore[] Declared(
        string kind, NamespacedId owner, NamespacedId module, IReadOnlyList<NamespacedId> ids, string access)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var declared = new IWorldStore[ids.Count];
        for (var i = 0; i < declared.Length; i++)
        {
            declared[i] = Find(ids[i]) ?? throw new WorldLoadException(
                $"{kind} '{owner}' of module '{module}' declares that it {access} store '{ids[i]}', which no "
                + "module registered.");
        }

        return declared;
    }

    /// <summary>
    /// The stores of a world: the tables and the entity components its modules registered (a component is
    /// a store too, design section 4.3) and the world's own store of its entity IDs, each under its own ID
    /// in the one ID space.
    /// </summary>
    /// <exception cref="WorldLoadException">Two stores share an ID.</exception>
    internal static WorldStores Of(
        IReadOnlyList<StoreRegistration> tables, IReadOnlyList<Component> components, EntityIdStore entityIds)
    {
        RefuseAnIdTwoStoresHave(tables, components, entityIds.Id);

        var stores = new IWorldStore[tables.Count + components.Count + 1];
        for (var i = 0; i < tables.Count; i++)
        {
            stores[i] = tables[i].Store;
        }

        for (var i = 0; i < components.Count; i++)
        {
            stores[tables.Count + i] = components[i];
        }

        stores[^1] = entityIds;
        var ids = new NamespacedId[stores.Length];
        for (var i = 0; i < stores.Length; i++)
        {
            ids[i] = stores[i].Id;
        }

        Array.Sort(ids, stores);
        return new WorldStores(ids, stores);
    }

    private static NamespacedId[] DecimalOnesOf(NamespacedId[] ids, IWorldStore[] stores)
    {
        var decimals = 0;
        for (var i = 0; i < stores.Length; i++)
        {
            if (stores[i].HoldsDecimalNumbers)
            {
                decimals++;
            }
        }

        if (decimals == 0)
        {
            return [];
        }

        var held = new NamespacedId[decimals];
        var at = 0;
        for (var i = 0; i < stores.Length; i++)
        {
            if (stores[i].HoldsDecimalNumbers)
            {
                held[at++] = ids[i];
            }
        }

        return held;
    }

    private static void RefuseAnIdTwoStoresHave(
        IReadOnlyList<StoreRegistration> tables, IReadOnlyList<Component> components, NamespacedId entityIds)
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
        var ofTheWorld = Array.BinarySearch(ids, entityIds);
        if (ofTheWorld >= 0)
        {
            throw new WorldLoadException(
                $"Module '{modules[ofTheWorld]}' registered a store under the store ID '{entityIds}', which is "
                + "the ID of every world's own store of its entity IDs.");
        }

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
