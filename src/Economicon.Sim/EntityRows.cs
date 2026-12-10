// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The entities of one archetype table, as an <see cref="EntityQuery"/> hands them to a system: their IDs in
/// ascending order, and through <see cref="Component{T}.Read(EntityRows)"/> and
/// <see cref="Component{T}.Write(EntityRows)"/> each component's values in the same row order, all in the
/// world's own memory. It cannot be kept past the system's run, which is as long as the rows stay where
/// they are: the world moves them when it next applies structural changes.
/// </summary>
public readonly ref struct EntityRows
{
    internal EntityRows(EntityTables tables, int table, ReadOnlySpan<EntityId> ids)
    {
        Tables = tables;
        Table = table;
        Ids = ids;
    }

    /// <summary>The ID of the entity in each row, ascending; never empty.</summary>
    public ReadOnlySpan<EntityId> Ids { get; }

    /// <summary>The tables of the one world the rows are in.</summary>
    internal EntityTables Tables { get; }

    /// <summary>The number of the table among the world's tables.</summary>
    internal int Table { get; }
}
