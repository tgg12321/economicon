// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One kind of data the entities of a world carry, known by its ID (design section 4.3). What an archetype is
/// made of; the values are reached through the typed <see cref="Component{T}"/> a module was handed.
/// </summary>
public abstract class Component
{
    private protected Component(NamespacedId id, NamespacedId module, EntityTables tables)
    {
        Id = id;
        Module = module;
        Tables = tables;
    }

    /// <summary>The component's identity, <c>pack:name</c>, the same in every run.</summary>
    public NamespacedId Id { get; }

    /// <summary>The module that registered the component: the one a load error about it names.</summary>
    internal NamespacedId Module { get; }

    /// <summary>The tables of the one world the component was registered for.</summary>
    internal EntityTables Tables { get; }

    // What a table asks of each of its columns without knowing the type of the values: one call per column
    // for a whole batch, never one per entity.

    /// <summary>Before any column is added: the world has <paramref name="tableCount"/> tables.</summary>
    internal abstract void Bind(int tableCount);

    /// <summary>Gives table <paramref name="table"/> a column and a staging column of <paramref name="rows"/> rows.</summary>
    internal abstract void AddColumn(int table, int rows);

    internal abstract void Grow(int table, int rows);

    internal abstract void GrowStaged(int table, int rows);

    /// <summary>Moves the rows of the table's column as <paramref name="merge"/> planned.</summary>
    internal abstract void Move(int table, RowMerge merge);

    /// <summary>
    /// Copies each spawn's staged value to the row it landed on, then zeroes the table's
    /// <paramref name="stagedRows"/> staged rows, so the next spawn staged there starts from zeros.
    /// </summary>
    internal abstract void Place(int table, ReadOnlySpan<SpawnedRow> spawns, ReadOnlySpan<int> rows, int stagedRows);
}
