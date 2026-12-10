// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// Random batches of removals and spawns over a <see cref="HerdModule"/> world, with a plain list beside it
/// of what every live entity should hold. After each batch the world's tables are compared with the list, so
/// a row that lost its entity is found in the batch that lost it.
/// </summary>
internal sealed class HerdChurn(World world, HerdModule herd, int seed)
{
    private const int MostRemovals = 6;
    private const int MostSpawns = 8;

    private readonly Random _random = new(seed);
    private readonly List<(EntityId Id, Archetype Kind, long Age)> _live = [];
    private long _nextAge = 1;

    /// <summary>One batch; what is wrong with the tables after it, or null when nothing is.</summary>
    internal string? Batch()
    {
        var removed = new EntityId[_random.Next(int.Min(_live.Count, MostRemovals) + 1)];
        for (var i = 0; i < removed.Length; i++)
        {
            var at = _random.Next(_live.Count);
            removed[i] = _live[at].Id;
            _live.RemoveAt(at);
        }

        var room = WorldHost.MaximumLiveEntityIds - _live.Count;
        var staged = new StagedSpawn[_random.Next(int.Min(room, MostSpawns) + 1)];
        var spawned = new (Archetype Kind, long Age)[staged.Length];
        for (var i = 0; i < staged.Length; i++)
        {
            spawned[i] = (Kinds[_random.Next(Kinds.Length)], _nextAge++);
            staged[i] = Stage(spawned[i].Kind, spawned[i].Age);
        }

        var ids = StructuralChanges.Apply(world, removed, staged);
        for (var i = 0; i < ids.Length; i++)
        {
            _live.Add((ids[i], spawned[i].Kind, spawned[i].Age));
        }

        return Fault();
    }

    private Archetype[] Kinds => [herd.Stones, herd.Trees, herd.Mules];

    private StagedSpawn Stage(Archetype kind, long age)
    {
        var staged = world.EntityTables.Stage(kind);
        herd.Place.Stage(staged, new Place(age, -age));
        if (kind != herd.Stones)
        {
            herd.Age.Stage(staged, age);
        }

        if (kind == herd.Mules)
        {
            herd.Load.Stage(staged, new Load(age, Crates: 1, Hold: 2));
        }

        return staged;
    }

    private string? Fault()
    {
        var rows = 0;
        foreach (var kind in Kinds)
        {
            var ids = world.EntityTables.Ids(kind);
            rows += ids.Length;
            for (var row = 1; row < ids.Length; row++)
            {
                if (ids[row - 1] >= ids[row])
                {
                    return $"row {row} holds {ids[row]} after {ids[row - 1]}";
                }
            }
        }

        if (rows != _live.Count)
        {
            return $"{rows} rows for {_live.Count} live entities";
        }

        foreach (var (id, kind, age) in _live)
        {
            var held = herd.Place.Read(id) == new Place(age, -age)
                && (kind == herd.Stones || herd.Age.Read(id) == age)
                && (kind != herd.Mules || herd.Load.Read(id) == new Load(age, Crates: 1, Hold: 2));
            if (!held)
            {
                return $"entity {id} of age {age} holds another entity's values";
            }
        }

        return null;
    }
}
