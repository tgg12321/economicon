// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The entity side of the <c>publish-load</c> scenario: a place of two fixed-point values on every entity,
/// spread over four archetypes, moved every tick, and the tick that removes entities and spawns as many in
/// their place. It reaches the entities only through the public API, as a mod does;
/// <see cref="PublishLoadModule"/> is what a host registers.
/// </summary>
internal sealed class PublishLoad
{
    // How far apart the rows a tick starts removing from lie from one tick to the next: a prime, so ticks
    // walk over a table rather than removing the rows the tick before them did (CoreLoad's own stride).
    private const long RemovalStartStride = 7_919;

    // How far a tick moves a place: a raw count, so a move is one addition and a place never leaves the
    // range a Fixed64 holds over a long run.
    private const long MovedPerTick = 1_024;

    private readonly Component<Fixed64> _east;
    private readonly Component<Fixed64> _north;
    private readonly Component<long> _weight;
    private readonly Component<long> _age;

    // One archetype per set of the two fillers, so the publication walks four tables as core-load's own
    // entities do: the place is on all four, which is what makes every entity of the world publishable.
    private readonly Archetype _placed;
    private readonly Archetype _weighed;
    private readonly Archetype _aged;
    private readonly Archetype _whole;

    private readonly EntityQuery _every;

    private readonly int _churnPerTable;
    private readonly long _fillTicks;

    /// <summary>
    /// Registers the load's components, archetypes and query with the world being built, and keeps what it
    /// is handed for that world: a module registers one load per world it is built into.
    /// </summary>
    internal PublishLoad(ModuleBuilder builder, int churnPerTable, int fillTicks)
    {
        _east = builder.AddComponent<Fixed64>(PublishLoadModule.EastId);
        _north = builder.AddComponent<Fixed64>(PublishLoadModule.NorthId);
        _weight = builder.AddComponent<long>(PublishLoadModule.WeightId);
        _age = builder.AddComponent<long>(PublishLoadModule.AgeId);
        _placed = builder.AddArchetype(_east, _north);
        _weighed = builder.AddArchetype(_east, _north, _weight);
        _aged = builder.AddArchetype(_east, _north, _age);
        _whole = builder.AddArchetype(_east, _north, _weight, _age);
        _every = builder.AddQuery(_east, _north);
        _churnPerTable = churnPerTable;
        _fillTicks = fillTicks;
    }

    /// <summary>Moves every entity's place, so each tick's values differ from the tick before's.</summary>
    internal void Move()
    {
        var moved = Fixed64.FromRaw(MovedPerTick);
        foreach (var table in _every)
        {
            var east = _east.Write(table);
            var north = _north.Write(table);
            for (var row = 0; row < east.Length; row++)
            {
                east[row] += moved;
                north[row] -= moved;
            }
        }
    }

    /// <summary>
    /// Records the tick's removals and spawns. While the world is still filling, a tick only spawns; from
    /// then on it removes as many entities as it spawns, so the world holds the size it churns at.
    /// </summary>
    internal void Churn(in SystemContext context)
    {
        if (context.Tick >= _fillTicks)
        {
            this.RecordRemovals(in context);
        }

        this.RecordSpawns(in context);
    }

    // As many removals from every table as every archetype is spawned into below, evenly spaced from a place
    // that walks on every tick, so no row is picked twice and the walk is one rotation (CoreLoad's rule).
    private void RecordRemovals(in SystemContext context)
    {
        foreach (var table in _every)
        {
            var ids = table.Ids;
            var step = ids.Length / _churnPerTable;
            var at = (int)(context.Tick * RemovalStartStride % ids.Length);
            for (var pick = 0; pick < _churnPerTable; pick++)
            {
                context.Remove(ids[at]);
                at += step;
                if (at >= ids.Length)
                {
                    at -= ids.Length;
                }
            }
        }
    }

    // The same number into every archetype, in one fixed order, so a spawn mostly lands in a table other
    // than the one whose freed slot it takes.
    private void RecordSpawns(in SystemContext context)
    {
        this.RecordSpawns(in context, _placed, weight: false, age: false);
        this.RecordSpawns(in context, _weighed, weight: true, age: false);
        this.RecordSpawns(in context, _aged, weight: false, age: true);
        this.RecordSpawns(in context, _whole, weight: true, age: true);
    }

    private void RecordSpawns(in SystemContext context, Archetype archetype, bool weight, bool age)
    {
        // The tick's own number is in every value a spawn starts with, so no two ticks spawn the same values
        // and a tick that was skipped or run twice shows in the world's hash.
        var tick = context.Tick;
        for (var spawn = 0; spawn < _churnPerTable; spawn++)
        {
            var spawned = context.Spawn(archetype);
            spawned.Set(_east, Fixed64.FromRaw(tick + spawn));
            spawned.Set(_north, Fixed64.FromRaw(tick - spawn));
            if (weight)
            {
                spawned.Set(_weight, tick + spawn);
            }

            if (age)
            {
                spawned.Set(_age, tick - spawn);
            }
        }
    }
}
