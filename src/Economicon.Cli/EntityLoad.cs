// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The work of the <c>entity-load</c> scenario: three entity components in four archetypes, one tick that
/// adds to one component of every entity, and one that removes entities and spawns as many in their place
/// through the world's command buffer. It reaches the entities only through Economicon.Sim's public API, as
/// a mod does; <see cref="EntityLoadModule"/> is what a host registers.
/// </summary>
internal sealed class EntityLoad
{
    // Half of a table's removals come from its lowest tenth, so many of the slots a tick frees are low and
    // the spawns that reuse them land near the front of a table rather than at its end, which is the shape
    // the layout spike measured (progress.md, T1).
    private const int LowestBandInTenths = 10;

    // How far apart the rows a tick starts removing from lie from one tick to the next: a prime, so ticks
    // walk over a band rather than removing the rows the tick before them did.
    private const long StartStride = 7_919;

    private readonly Component<long> _counter;
    private readonly Component<Extent> _extent;
    private readonly Component<long> _weight;

    // One archetype per set of the three components, each wider than the last but for the last two, which
    // differ in which of the two wider components they have.
    private readonly Archetype _counted;
    private readonly Archetype _extended;
    private readonly Archetype _weighed;
    private readonly Archetype _whole;

    // Every entity of the load: all four archetypes have the counter.
    private readonly EntityQuery _every;

    private readonly int _churnPerTable;
    private readonly long _fillTicks;

    /// <summary>
    /// Registers the load's components, archetypes and query with the world being built, and keeps what it
    /// is handed for that world: a module registers one load per world it is built into.
    /// </summary>
    internal EntityLoad(ModuleBuilder builder, int churnPerTable, int fillTicks)
    {
        _counter = builder.AddComponent<long>(EntityLoadModule.CounterId);
        _extent = builder.AddComponent<Extent>(EntityLoadModule.ExtentId);
        _weight = builder.AddComponent<long>(EntityLoadModule.WeightId);
        _counted = builder.AddArchetype(_counter);
        _extended = builder.AddArchetype(_counter, _extent);
        _weighed = builder.AddArchetype(_counter, _weight);
        _whole = builder.AddArchetype(_counter, _extent, _weight);
        _every = builder.AddQuery(_counter);
        _churnPerTable = churnPerTable;
        _fillTicks = fillTicks;
    }

    /// <summary>Adds the tick's number to the counter of every entity, table by table in entity ID order.</summary>
    internal void Update(in SystemContext context)
    {
        var tick = context.Tick;
        foreach (var rows in _every)
        {
            var counters = _counter.Write(rows);
            for (var row = 0; row < counters.Length; row++)
            {
                counters[row] += tick;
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
            RecordRemovals(in context);
        }

        RecordSpawns(in context);
    }

    // Picks the rows of each band evenly, from a place that walks on every tick: the step is at least one row
    // wide and the picks span less than the band, so no row is picked twice and the walk is one rotation.
    private static void RecordRemovals(in SystemContext context, ReadOnlySpan<EntityId> band, int picks)
    {
        var step = band.Length / picks;
        var at = (int)(context.Tick * StartStride % band.Length);
        for (var pick = 0; pick < picks; pick++)
        {
            context.Remove(band[at]);
            at += step;
            if (at >= band.Length)
            {
                at -= band.Length;
            }
        }
    }

    // As many removals from every table, half from its lowest tenth and half from the rest, as every
    // archetype is spawned into below: a table then holds the rows it held before the tick.
    private void RecordRemovals(in SystemContext context)
    {
        var picks = _churnPerTable / 2;
        foreach (var rows in _every)
        {
            var ids = rows.Ids;
            var lowest = ids.Length / LowestBandInTenths;
            RecordRemovals(in context, ids[..lowest], picks);
            RecordRemovals(in context, ids[lowest..], picks);
        }
    }

    // The same number into every archetype, in one fixed order, so a spawn mostly lands in a table other
    // than the one whose freed slot it takes (progress.md, T1).
    private void RecordSpawns(in SystemContext context)
    {
        RecordSpawns(in context, _counted, extent: false, weight: false);
        RecordSpawns(in context, _extended, extent: true, weight: false);
        RecordSpawns(in context, _weighed, extent: false, weight: true);
        RecordSpawns(in context, _whole, extent: true, weight: true);
    }

    private void RecordSpawns(in SystemContext context, Archetype archetype, bool extent, bool weight)
    {
        // The tick's own number is in every value a spawn starts with, so no two ticks spawn the same values
        // and a tick that was skipped or run twice shows in the world's hash.
        var tick = context.Tick;
        for (var spawn = 0; spawn < _churnPerTable; spawn++)
        {
            var spawned = context.Spawn(archetype);
            spawned.Set(_counter, tick + spawn);
            if (extent)
            {
                spawned.Set(_extent, new Extent(tick, spawn));
            }

            if (weight)
            {
                spawned.Set(_weight, tick - spawn);
            }
        }
    }
}
