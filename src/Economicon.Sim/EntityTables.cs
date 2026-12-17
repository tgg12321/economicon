// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The entity storage of one world: its components, one table per archetype, and where each live entity's
/// row is (design section 4.3). The modules register components and archetypes into it while the world is
/// built; from then on it changes only a batch of spawns and removals at a time.
/// </summary>
internal sealed class EntityTables
{
    private readonly int _startingRows;
    private readonly int _maximumRows;
    private readonly List<Component> _components = [];
    private readonly List<Archetype> _archetypes = [];
    private readonly List<EntityQuery> _queries = [];
    private readonly RowMerge _merge = new();

    // In the one order tables are visited in (work/m1-entities/progress.md, T1): by their components' IDs.
    private ArchetypeTable[] _tables = [];

    // By slot. A removed entity's entry is left as it was: what says a row is an entity's is the ID in the
    // row, so an entry can go stale without a lookup being wrong.
    private EntityLocation[] _locations = [];

    /// <summary>
    /// The storage of a world whose tables start with <paramref name="startingRows"/> rows each and which
    /// holds at most <paramref name="maximumRows"/> entities at once.
    /// </summary>
    internal EntityTables(int startingRows, int maximumRows)
    {
        _startingRows = startingRows;
        _maximumRows = maximumRows;
    }

    /// <summary>Every component registered, in the order the modules registered them.</summary>
    internal IReadOnlyList<Component> Components => _components;

    /// <summary>The most entities the world may hold at once: what bounds every row count read back.</summary>
    internal int MaximumRows => _maximumRows;

    /// <summary>One table per archetype, in the one order tables are visited in: by their components' IDs.</summary>
    internal ReadOnlySpan<ArchetypeTable> Tables => _tables;

    /// <summary>
    /// Replaces the rows of <paramref name="table"/> with <paramref name="ids"/>, which a component read
    /// back out of its own byte form: the IDs are in every one of the table's components' bytes, so each of
    /// them brings the same rows and the first to be read is what the table takes.
    /// </summary>
    internal void Restore(ArchetypeTable table, ReadOnlySpan<EntityId> ids)
    {
        // The IDs are ascending, so the last one has the highest slot of them all.
        if (!ids.IsEmpty)
        {
            HoldSlot(ids[^1].Slot);
        }

        table.Restore(ids, _locations);
    }

    internal void Add(Component component) => _components.Add(component);

    /// <summary>Registers the archetype of exactly <paramref name="components"/>.</summary>
    /// <exception cref="ArgumentException">
    /// No component is named, a component is named twice, or one is registered for another world.
    /// </exception>
    internal Archetype AddArchetype(ReadOnlySpan<Component> components)
    {
        // A component is where a row lives: its column holds the row's value and its byte form carries the
        // row's entity ID. An entity of an archetype with no component would therefore have a row in no
        // store of the world, which no snapshot could hold and no restore could put back - the world would
        // say the entity is alive with nowhere to find its row (work/m2-snapshots/progress.md, T12).
        if (components.IsEmpty)
        {
            throw new ArgumentException(
                "An archetype must have at least one component: an entity of one with none would have a row "
                + "in no store, so a snapshot of the world could not hold it and a restore would leave the "
                + "world saying it is alive with nowhere to find its row. Give the archetype a component to "
                + "mark it by, even a single byte, if its entities carry no data.",
                nameof(components));
        }

        var sorted = OfThisWorld(components, "An archetype");
        var ids = new NamespacedId[sorted.Length];
        for (var i = 0; i < sorted.Length; i++)
        {
            ids[i] = sorted[i].Id;
        }

        Array.Sort(ids, sorted);
        for (var i = 1; i < sorted.Length; i++)
        {
            if (sorted[i] == sorted[i - 1])
            {
                throw new ArgumentException(
                    $"An archetype cannot have component '{sorted[i].Id}' twice.", nameof(components));
            }
        }

        var archetype = new Archetype(this, sorted);
        _archetypes.Add(archetype);
        return archetype;
    }

    /// <summary>Registers the query for the entities that have every one of <paramref name="components"/>.</summary>
    /// <exception cref="ArgumentException">A component is one registered for another world.</exception>
    internal EntityQuery AddQuery(ReadOnlySpan<Component> components)
    {
        var query = new EntityQuery(this, OfThisWorld(components, "A query"));
        _queries.Add(query);
        return query;
    }

    /// <summary>
    /// Makes the tables, once every module has registered: one per set of components, numbered in the order
    /// of their components' IDs, so neither the order modules registered in nor which entity spawned first
    /// decides the order tables are visited in.
    /// </summary>
    internal void Build()
    {
        var ordered = _archetypes.ToArray();
        var order = new ByComponentIds();
        Array.Sort(ordered, order);

        // Archetypes of the same components are one table, and the sort put them side by side.
        var tableCount = 0;
        for (var i = 0; i < ordered.Length; i++)
        {
            if (i == 0 || order.Compare(ordered[i - 1], ordered[i]) != 0)
            {
                tableCount++;
            }

            ordered[i].Table = tableCount - 1;
        }

        foreach (var component in _components)
        {
            component.Bind(tableCount);
        }

        _tables = new ArchetypeTable[tableCount];
        foreach (var archetype in ordered)
        {
            _tables[archetype.Table] ??=
                new ArchetypeTable(archetype.Table, archetype.Components, _startingRows, _maximumRows);
        }

        foreach (var query in _queries)
        {
            query.Bind(TablesWithEvery(query.Components));
        }
    }

    /// <summary>The IDs of the entities of <paramref name="archetype"/> in row order: ascending ID order.</summary>
    internal ReadOnlySpan<EntityId> Ids(Archetype archetype) => _tables[archetype.Table].Ids;

    /// <summary>
    /// Stages an entity to be spawned into <paramref name="archetype"/>: every component zero until
    /// <see cref="Component{T}.Stage"/> gives it a value. It is spawned by the next <see cref="Apply"/>.
    /// </summary>
    internal StagedSpawn Stage(Archetype archetype) => _tables[archetype.Table].Stage();

    /// <summary>
    /// Applies one batch of structural changes, what the world does at
    /// <see cref="SystemPhase.ApplyStructuralChanges"/>: the rows of <paramref name="removed"/> go, and each
    /// staged spawn becomes a row under the ID at the same place in <paramref name="spawnedIds"/>. The
    /// entity IDs are the caller's to take back and hand out, in the order it decides; a spawned ID may be
    /// on the slot of an entity removed in the same batch. The lists may be in any order.
    /// </summary>
    /// <param name="removed">Entities that have a row, each named once.</param>
    /// <param name="spawned">Every spawn staged since the last batch.</param>
    /// <param name="spawnedIds">The ID of each spawn, alive and with no row yet.</param>
    internal void Apply(
        ReadOnlySpan<EntityId> removed, ReadOnlySpan<StagedSpawn> spawned, ReadOnlySpan<EntityId> spawnedIds)
    {
        // Every removed row is found before any table takes a spawn: a spawn may be on the slot of an entity
        // another table is still to remove, and would overwrite where that entity's row is
        // (work/m1-entities/progress.md, T1).
        foreach (var entity in removed)
        {
            var at = Locate(entity);
            _tables[at.Table].Remove(at.Row);
        }

        for (var i = 0; i < spawned.Length; i++)
        {
            HoldSlot(spawnedIds[i].Slot);
            _tables[spawned[i].Table].Spawn(spawnedIds[i], spawned[i].Row);
        }

        foreach (var table in _tables)
        {
            table.Merge(_merge, _locations);
        }
    }

    /// <summary>
    /// Drops every row staged since the last batch, which a tick that threw before its batch leaves staged:
    /// nothing holds a staged row once the commands that named it are dropped, and a world whose ticks keep
    /// failing would otherwise grow the staging of every table it stages into.
    /// </summary>
    internal void DropStaged()
    {
        foreach (var table in _tables)
        {
            table.DropStaged();
        }
    }

    /// <summary>The components <paramref name="entity"/> has: those of its archetype.</summary>
    /// <exception cref="ArgumentException"><paramref name="entity"/> has no row in this world.</exception>
    internal ReadOnlySpan<Component> ComponentsOf(EntityId entity) => _tables[Locate(entity).Table].Components;

    /// <summary>Where the row of <paramref name="entity"/> is.</summary>
    /// <exception cref="ArgumentException"><paramref name="entity"/> has no row in this world.</exception>
    internal EntityLocation Locate(EntityId entity)
    {
        if (TryLocate(entity, out var at))
        {
            return at;
        }

        ThrowHasNoRow(entity);
        return default;
    }

    /// <summary>
    /// Where the row of <paramref name="entity"/> is, or false when it has none here: for a caller that asks
    /// whether an entity is alive in this world rather than being thrown at.
    /// </summary>
    internal bool TryLocate(EntityId entity, out EntityLocation at)
    {
        var slot = entity.Slot;
        if ((uint)slot < (uint)_locations.Length)
        {
            at = _locations[slot];
            if (_tables[at.Table].Holds(at.Row, entity))
            {
                return true;
            }
        }

        at = default;
        return false;
    }

    [DoesNotReturn]
    private static void ThrowHasNoRow(EntityId entity) =>
        throw new ArgumentException(
            $"Entity {entity} is not alive in this world: it was removed, it was never spawned, or it belongs "
            + "to another world.",
            nameof(entity));

    private Component[] OfThisWorld(ReadOnlySpan<Component> components, string named)
    {
        var own = components.ToArray();
        foreach (var component in own)
        {
            ArgumentNullException.ThrowIfNull(component, nameof(components));
            if (component.Tables != this)
            {
                throw new ArgumentException(
                    $"{named} cannot name component '{component.Id}': it was registered for another world. "
                    + "A module registers its components again for every world it is in.",
                    nameof(components));
            }
        }

        return own;
    }

    // In the tables' own order, so a query visits them in the one order tables are visited in.
    private ArchetypeTable[] TablesWithEvery(Component[] components)
    {
        var matched = new List<ArchetypeTable>();
        foreach (var table in _tables)
        {
            if (table.HasEvery(components))
            {
                matched.Add(table);
            }
        }

        return [.. matched];
    }

    private void HoldSlot(int slot)
    {
        if (slot < _locations.Length)
        {
            return;
        }

        // Doubling, up to what the world may hold at once, as the allocator that hands out the slots does.
        var doubled = long.Min((long)_locations.Length * 2, _maximumRows);
        Array.Resize(ref _locations, (int)long.Max(slot + 1L, doubled));
    }

    // The one order of tables: component IDs compared one by one, a set that is the start of another first.
    private sealed class ByComponentIds : IComparer<Archetype>
    {
        public int Compare(Archetype? left, Archetype? right)
        {
            var ours = left!.Components;
            var theirs = right!.Components;
            for (var i = 0; i < ours.Length && i < theirs.Length; i++)
            {
                var byId = ours[i].Id.CompareTo(theirs[i].Id);
                if (byId != 0)
                {
                    return byId;
                }
            }

            return ours.Length.CompareTo(theirs.Length);
        }
    }
}
