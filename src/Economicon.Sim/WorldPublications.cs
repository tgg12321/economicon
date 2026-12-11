// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The publications of one world, in ordinal ID order whatever order the modules registered them in. Built
/// once at world build and never changed, so a publication is found by binary search over an array: no
/// dictionary, and no order that could differ between two machines.
/// </summary>
internal sealed class WorldPublications
{
    private readonly NamespacedId[] _ids;
    private readonly RegisteredPublication[] _publications;

    private WorldPublications(NamespacedId[] ids, RegisteredPublication[] publications)
    {
        _ids = ids;
        _publications = publications;
    }

    /// <summary>Every publication of the world, in ordinal ID order.</summary>
    internal ReadOnlySpan<RegisteredPublication> All => _publications;

    /// <summary>The publication registered under <paramref name="id"/>, or null when there is none.</summary>
    internal RegisteredPublication? Find(NamespacedId id)
    {
        var at = Array.BinarySearch(_ids, id);
        return at < 0 ? null : _publications[at];
    }

    /// <summary>From here on, every publication's reads are checked.</summary>
    internal void CheckedBy(SystemStoreAccess check)
    {
        foreach (var publication in _publications)
        {
            publication.CheckedBy(check);
        }
    }

    /// <summary>
    /// The publications of a world: what <paramref name="registered"/> declared, with every column and every
    /// declared read resolved to the stores of the world being built.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// Two publications share an ID, or one names no column at all, a store no module registered, a store
    /// that is not a table, or a column that store does not have.
    /// </exception>
    internal static WorldPublications Of(IReadOnlyList<PublicationRegistration> registered, WorldStores stores)
    {
        var ids = new NamespacedId[registered.Count];
        var publications = new RegisteredPublication[registered.Count];
        for (var i = 0; i < registered.Count; i++)
        {
            publications[i] = Resolved(registered[i], stores);
            ids[i] = publications[i].Id;
        }

        Array.Sort(ids, publications);
        RefuseAnIdTwoPublicationsHave(ids, publications);
        return new WorldPublications(ids, publications);
    }

    private static RegisteredPublication Resolved(PublicationRegistration registration, WorldStores stores)
    {
        var declaration = registration.Declaration;
        var columns = declaration.Columns;
        if (columns.Length == 0)
        {
            throw new WorldLoadException(
                $"Publication '{declaration.Id}' of module '{registration.Module}' copies no column: a "
                + "publication names the store columns it copies when it is declared.");
        }

        var tables = new TableStore[columns.Length];
        var numbers = new int[columns.Length];
        var holdsCounts = new bool[columns.Length];
        for (var i = 0; i < columns.Length; i++)
        {
            tables[i] = TableOf(declaration.Id, registration.Module, columns[i], stores);
            numbers[i] = columns[i].Column;
            holdsCounts[i] = tables[i].ColumnTypeAt(numbers[i]) == typeof(long);
        }

        return new RegisteredPublication(
            declaration.Id,
            registration.Module,
            tables,
            numbers,
            holdsCounts,
            stores.Declared("Publication", declaration.Id, registration.Module, declaration.Reads, "reads"),
            declaration.PreviousValues);
    }

    private static TableStore TableOf(
        NamespacedId publication, NamespacedId module, PublishedColumn column, WorldStores stores)
    {
        var store = stores.Find(column.Store);
        if (store is null)
        {
            throw new WorldLoadException(
                $"Publication '{publication}' of module '{module}' copies a column of store "
                + $"'{column.Store}', which no module registered.");
        }

        if (store is not TableStore table)
        {
            throw new WorldLoadException(
                $"Publication '{publication}' of module '{module}' copies a column of store "
                + $"'{column.Store}', which is not a table store: a publication copies the columns of a "
                + "table.");
        }

        if (column.Column < 0 || column.Column >= table.ColumnCount)
        {
            throw new WorldLoadException(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"Publication '{publication}' of module '{module}' copies column {column.Column} of store "
                + $"'{column.Store}', which has {table.ColumnCount} columns."));
        }

        return table;
    }

    // Sorted, so two publications sharing an ID land next to each other.
    private static void RefuseAnIdTwoPublicationsHave(
        NamespacedId[] ids, RegisteredPublication[] publications)
    {
        for (var i = 1; i < ids.Length; i++)
        {
            if (ids[i] != ids[i - 1])
            {
                continue;
            }

            // The two modules in ID order: equal IDs sort in either order, and what a host prints may not
            // depend on which module happened to register first.
            var left = publications[i - 1].Module;
            var right = publications[i].Module;
            throw new WorldLoadException(
                $"Two publications have the ID '{ids[i]}': one from module "
                + $"'{(left <= right ? left : right)}' and one from module "
                + $"'{(left <= right ? right : left)}'.");
        }
    }
}
