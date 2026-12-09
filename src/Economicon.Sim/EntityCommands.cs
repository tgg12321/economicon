// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The command buffer of one world: the spawns and removals its systems have recorded and the world has
/// still to apply (design section 4.4). Recording changes nothing a system can see; the world applies the
/// lot at <see cref="SystemPhase.ApplyStructuralChanges"/>. Its lists are kept from tick to tick, so a tick
/// that records no more than an earlier one allocates nothing.
/// </summary>
internal sealed class EntityCommands
{
    // What a list that started empty grows to first.
    private const int FirstCommands = 16;

    private readonly EntityTables _tables;

    private EntityId[] _removed;
    private int _removedCount;

    // Each spawn's staged values and, once the allocator has handed it out, its ID at the same place.
    private StagedSpawn[] _spawned;
    private EntityId[] _spawnedIds;
    private int _spawnedCount;

    /// <summary>
    /// The buffer of the world whose entities live in <paramref name="tables"/>, with room for
    /// <paramref name="startingCommands"/> spawns and as many removals before it grows.
    /// </summary>
    internal EntityCommands(EntityTables tables, int startingCommands)
    {
        _tables = tables;
        _removed = new EntityId[startingCommands];
        _spawned = new StagedSpawn[startingCommands];
        _spawnedIds = new EntityId[startingCommands];
    }

    /// <summary>Records the spawn of an entity of <paramref name="archetype"/>, every component zero.</summary>
    /// <exception cref="ArgumentException"><paramref name="archetype"/> was registered for another world.</exception>
    internal NewEntity Spawn(Archetype archetype)
    {
        ArgumentNullException.ThrowIfNull(archetype);
        if (archetype.Tables != _tables)
        {
            throw new ArgumentException(
                "An entity cannot be spawned with this archetype: it was registered for another world. A "
                + "module registers its archetypes again for every world it is in.",
                nameof(archetype));
        }

        if (_spawnedCount == _spawned.Length)
        {
            var grown = Doubled(_spawned.Length);
            Array.Resize(ref _spawned, grown);
            Array.Resize(ref _spawnedIds, grown);
        }

        var staged = _tables.Stage(archetype);
        _spawned[_spawnedCount++] = staged;
        return new NewEntity(_tables, staged);
    }

    /// <summary>Records the removal of <paramref name="entity"/>.</summary>
    internal void Remove(EntityId entity)
    {
        if (_removedCount == _removed.Length)
        {
            Array.Resize(ref _removed, Doubled(_removed.Length));
        }

        _removed[_removedCount++] = entity;
    }

    /// <summary>
    /// Applies everything recorded since the last call and empties the buffer: <paramref name="ids"/> takes
    /// the removed IDs back and hands out the new ones, and the tables take the batch.
    /// </summary>
    internal void Apply(EntityIdAllocator ids)
    {
        if (_removedCount == 0 && _spawnedCount == 0)
        {
            return;
        }

        var removed = _removed.AsSpan(0, _removedCount);
        foreach (var entity in removed)
        {
            ids.Remove(entity);
        }

        var spawnedIds = _spawnedIds.AsSpan(0, _spawnedCount);
        for (var i = 0; i < spawnedIds.Length; i++)
        {
            spawnedIds[i] = ids.Allocate();
        }

        _tables.Apply(removed, _spawned.AsSpan(0, _spawnedCount), spawnedIds);
        _removedCount = 0;
        _spawnedCount = 0;
    }

    private static int Doubled(int capacity) => int.Max(FirstCommands, checked(capacity * 2));
}
