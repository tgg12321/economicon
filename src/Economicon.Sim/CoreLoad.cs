// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The entity side of the <c>core-load</c> scenario: three components in four archetypes, the pass that ten
/// systems each make over every entity in parallel chunks, and the tick that removes entities and spawns as
/// many in their place through the world's command buffer. It reaches the entities and the scheduler only
/// through the public API, as a mod does; <see cref="CoreLoadModule"/> is what a host registers.
/// </summary>
internal sealed class CoreLoad
{
    // How far apart the rows a tick starts removing from lie from one tick to the next: a prime, so ticks
    // walk over a table rather than removing the rows the tick before them did.
    private const long RemovalStartStride = 7_919;

    // Worked out where it is read and never held in a static field, as Fixed64.One itself is: a simulation
    // assembly keeps all state in a World (the determinism rule, pinned by SimStaticStateTests). The whole
    // expression is constants, so it costs the visit loop nothing.
    private static Fixed64 Half => Fixed64.FromRaw(Fixed64.One.Raw / 2);

    private readonly Component<Fixed64> _level;
    private readonly Component<CoreLoadExtent> _extent;
    private readonly Component<long> _weight;

    // One archetype per set of the three components, each wider than the last but for the last two, which
    // differ in which of the two wider components they have.
    private readonly Archetype _levelled;
    private readonly Archetype _extended;
    private readonly Archetype _weighed;
    private readonly Archetype _whole;

    // Every entity of the load: all four archetypes have the level.
    private readonly EntityQuery _every;

    private readonly int _churnPerTable;
    private readonly long _fillTicks;

    /// <summary>
    /// Registers the load's components, archetypes and query with the world being built, and keeps what it is
    /// handed for that world: a module registers one load per world it is built into.
    /// </summary>
    internal CoreLoad(ModuleBuilder builder, int churnPerTable, int fillTicks)
    {
        _level = builder.AddComponent<Fixed64>(CoreLoadModule.LevelId);
        _extent = builder.AddComponent<CoreLoadExtent>(CoreLoadModule.ExtentId);
        _weight = builder.AddComponent<long>(CoreLoadModule.WeightId);
        _levelled = builder.AddArchetype(_level);
        _extended = builder.AddArchetype(_level, _extent);
        _weighed = builder.AddArchetype(_level, _weight);
        _whole = builder.AddArchetype(_level, _extent, _weight);
        _every = builder.AddQuery(_level);
        _churnPerTable = churnPerTable;
        _fillTicks = fillTicks;
    }

    /// <summary>
    /// What a visit leaves in a level that held <paramref name="level"/>, given the next draw of its row's
    /// chunk: half of what it held and the draw. A level so stays under two however many visits it takes.
    /// </summary>
    internal static Fixed64 Visited(Fixed64 level, Fixed64 drawn) => (level * Half) + drawn;

    /// <summary>The entities every visit pass walks, in table order and ascending entity ID within a table.</summary>
    internal EntityQuery Every => _every;

    /// <summary>The level every visit pass reads and writes.</summary>
    internal Component<Fixed64> Level => _level;

    /// <summary>The entities the query holds now: the elements one visit pass splits into chunks.</summary>
    internal int LiveRows()
    {
        var rows = 0;
        foreach (var table in _every)
        {
            rows += table.Ids.Length;
        }

        return rows;
    }

    /// <summary>
    /// Records the tick's removals and spawns. While the world is still filling, a tick only spawns; from then
    /// on it removes as many entities as it spawns, so the world holds the size it churns at.
    /// </summary>
    internal void Churn(in SystemContext context)
    {
        if (context.Tick >= _fillTicks)
        {
            RecordRemovals(in context);
        }

        RecordSpawns(in context);
    }

    // As many removals from every table as every archetype is spawned into below, evenly spaced from a place
    // that walks on every tick: the step is at least one row wide and the picks span no more than the table,
    // so no row is picked twice and the walk is one rotation.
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

    // The same number into every archetype, in one fixed order, so a spawn mostly lands in a table other than
    // the one whose freed slot it takes.
    private void RecordSpawns(in SystemContext context)
    {
        RecordSpawns(in context, _levelled, extent: false, weight: false);
        RecordSpawns(in context, _extended, extent: true, weight: false);
        RecordSpawns(in context, _weighed, extent: false, weight: true);
        RecordSpawns(in context, _whole, extent: true, weight: true);
    }

    private void RecordSpawns(in SystemContext context, Archetype archetype, bool extent, bool weight)
    {
        // The tick's own number is in every value a spawn starts with, so no two ticks spawn the same values
        // and a tick that was skipped or run twice shows in the world's hash. A level starts at a raw count of
        // those two numbers, which is a fraction far under one: the visits above keep levels under two.
        var tick = context.Tick;
        for (var spawn = 0; spawn < _churnPerTable; spawn++)
        {
            var spawned = context.Spawn(archetype);
            spawned.Set(_level, Fixed64.FromRaw(tick + spawn));
            if (extent)
            {
                spawned.Set(_extent, new CoreLoadExtent(tick, spawn));
            }

            if (weight)
            {
                // Throwaway, never merged (work/m1-acceptance, T7): one line that reads the machine, to prove
                // the cross-machine comparison catches one. Two on Windows, one on Linux and macOS.
                spawned.Set(_weight, tick - spawn + Environment.NewLine.Length);
            }
        }
    }
}
