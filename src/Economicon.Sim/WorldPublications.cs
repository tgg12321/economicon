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
    /// The publications of a world: what <paramref name="registered"/> declared, with every column, every
    /// component and every declared read resolved to the stores and the entities of the world being built.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// Two publications share an ID, or one names nothing to copy at all, both store columns and
    /// components, a store or component no module registered, a store that is not a table, a column that
    /// store does not have, or a column or component whose values are not one <see cref="Fixed64"/> or one
    /// count.
    /// </exception>
    internal static WorldPublications Of(
        IReadOnlyList<PublicationRegistration> registered, WorldStores stores, EntityTables entities)
    {
        var ids = new NamespacedId[registered.Count];
        var publications = new RegisteredPublication[registered.Count];
        for (var i = 0; i < registered.Count; i++)
        {
            publications[i] = Resolved(registered[i], stores, entities);
            ids[i] = publications[i].Id;
        }

        Array.Sort(ids, publications);
        RefuseAnIdTwoPublicationsHave(ids, publications);
        return new WorldPublications(ids, publications);
    }

    private static RegisteredPublication Resolved(
        PublicationRegistration registration, WorldStores stores, EntityTables entities)
    {
        var declaration = registration.Declaration;
        var columns = declaration.Columns;
        var components = declaration.Components;
        if (columns.Length > 0 && components.Count > 0)
        {
            throw new WorldLoadException(
                $"Publication '{declaration.Id}' of module '{registration.Module}' copies both store columns "
                + "and entity components: a publication copies the columns of table stores or the components "
                + "of the entities that have them, never both.");
        }

        if (columns.Length == 0 && components.Count == 0)
        {
            throw new WorldLoadException(
                $"Publication '{declaration.Id}' of module '{registration.Module}' copies no column and no "
                + "component: a publication names the store columns or the entity components it copies when "
                + "it is declared.");
        }

        return components.Count > 0
            ? OfEntities(registration, stores, entities)
            : OfTableColumns(registration, stores);
    }

    // A publication of the entities that have every component it copies: the components are the set an
    // entity has to have and the values each of its rows carries, so the query is theirs.
    private static RegisteredEntityPublication OfEntities(
        PublicationRegistration registration, WorldStores stores, EntityTables entities)
    {
        var declaration = registration.Declaration;
        var copied = new Component[declaration.Components.Count];
        var holdsCounts = new bool[copied.Length];
        for (var i = 0; i < copied.Length; i++)
        {
            copied[i] = ComponentOf(declaration.Id, registration.Module, declaration.Components[i], stores);
            holdsCounts[i] = copied[i].FieldTypeAt(0) == typeof(long);
        }

        return new RegisteredEntityPublication(
            declaration.Id,
            registration.Module,
            copied,
            holdsCounts,
            entities.AddQuery(copied),
            stores.Declared("Publication", declaration.Id, registration.Module, declaration.Reads, "reads"),
            declaration.PreviousValues);
    }

    private static Component ComponentOf(
        NamespacedId publication, NamespacedId module, NamespacedId component, WorldStores stores)
    {
        if (stores.Find(component) is not Component found)
        {
            throw new WorldLoadException(
                $"Publication '{publication}' of module '{module}' copies component '{component}', which no "
                + "module registered as an entity component of this world.");
        }

        // One span of values a component, so a value is one number: a component of several fields would be
        // several strided columns, and which of them a row holds is nothing the declaration says.
        if (found.FieldCount != 1 || (found.FieldTypeAt(0) != typeof(Fixed64) && found.FieldTypeAt(0) != typeof(long)))
        {
            throw new WorldLoadException(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"Publication '{publication}' of module '{module}' copies component '{component}', whose "
                + $"values are {found.FieldCount} field(s) of {found.FieldTypeAt(0)}: a publication copies a "
                + $"component of one {typeof(Fixed64)} or one {typeof(long)}."));
        }

        return found;
    }

    private static RegisteredTablePublication OfTableColumns(
        PublicationRegistration registration, WorldStores stores)
    {
        var declaration = registration.Declaration;
        var columns = declaration.Columns;
        var tables = new TableStore[columns.Length];
        var numbers = new int[columns.Length];
        var holdsCounts = new bool[columns.Length];
        for (var i = 0; i < columns.Length; i++)
        {
            tables[i] = TableOf(declaration.Id, registration.Module, columns[i], stores);
            numbers[i] = columns[i].Column;
            holdsCounts[i] = tables[i].ColumnTypeAt(numbers[i]) == typeof(long);
        }

        return new RegisteredTablePublication(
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

        // One span of values a column, read as whole numbers or as exact fractions: a decimal column means
        // something only on the machine that wrote it, and a narrower width is no span of either.
        var held = table.ColumnTypeAt(column.Column);
        if (held != typeof(long) && held != typeof(Fixed64))
        {
            throw new WorldLoadException(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"Publication '{publication}' of module '{module}' copies column {column.Column} of store "
                + $"'{column.Store}', which holds {held}: a publication copies a column of "
                + $"{typeof(long)} or {typeof(Fixed64)}."));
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
