// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The watches one world holds and the changes they saw. A watch compares the values it names right after
/// each system that declared one of their stores to write: that is where the system's ID and its module are
/// in hand, and where the access grant has just been taken back, so the comparison reads the stores as a
/// host between two ticks does. The cost of a tick then grows with the watches set and not with the writes
/// made, and only a world that checks store access holds any (<see cref="World.Watch"/>).
/// </summary>
internal sealed class Watches
{
    // How many store IDs a refusal names before it says how many more there are. A refusal is read by
    // whoever set the watch rather than paged through, so it takes a small page of its own rather than the
    // host's paging limits (visibility rule, "Output is bounded").
    private const int StoresARefusalNames = 8;

    // A removal the tick applied where the structural-change phase begins belongs to no system of the
    // schedule: the engine's own step applies it, named the way the command step names itself (CommandStep).
    // Read once per world rather than held statically: nothing in a sim assembly is static and mutable, and
    // what a NamespacedId holds inside it can change (the determinism rule).
    /// <summary>
    /// The ID of the step of the tick that applies what the tick's systems recorded, and of the module the
    /// engine registers it under: what a watch error and a fault of that step both name.
    /// </summary>
    internal const string StructuralChangeStep = "engine:apply-structural-changes";
    internal const string EntitiesModule = "engine:entities";

    private readonly NamespacedId _structuralChangeStep = new(StructuralChangeStep);
    private readonly NamespacedId _entitiesModule = new(EntitiesModule);

    private readonly World _world;

    // A ring of the latest changes, taken once: a tick writes into it and never grows it.
    private readonly WatchedChange[] _logged;

    private readonly List<Watch> _watching = [];

    private int _next;

    internal Watches(World world, int capacity)
    {
        _world = world;
        _logged = new WatchedChange[capacity];
    }

    /// <summary>How many of the latest changes the ring still holds.</summary>
    internal int Count { get; private set; }

    /// <summary>How many changes the watches of this world logged in all, the ones it dropped among them.</summary>
    internal long Logged { get; private set; }

    /// <summary>The change <paramref name="index"/> places after the oldest one the ring still holds.</summary>
    internal WatchedChange At(int index)
    {
        var oldest = Count < _logged.Length ? 0 : _next;

        return _logged[(oldest + index) % _logged.Length];
    }

    /// <summary>Starts watching what <paramref name="query"/> names, from the values it holds right now.</summary>
    /// <exception cref="ArgumentException">
    /// The query names a whole store or a metric series, neither of which is a value to compare, or it names
    /// state this world does not hold.
    /// </exception>
    internal void Set(StateQuery query)
    {
        switch (query.Shape)
        {
            case StateQueryShape.Store:
                throw Refused(
                    query,
                    FormattableString.Invariant(
                        $"it names the whole store '{query.Id}', and a watch is set on an entity, a row or a field"));
            case StateQueryShape.Series:
                throw Refused(query, "it names a metric series, and a watch is set on state the world holds");
            case StateQueryShape.Entity:
                _watching.Add(OfEverythingAnEntityHolds(query));

                return;
            default:
                _watching.Add(OfWhatAStoreHolds(query));

                return;
        }
    }

    /// <summary>
    /// After the system at <paramref name="order"/> ran on <paramref name="tick"/>: the watches whose values
    /// that system could have moved compare them, and the rest cost one test of a flag.
    /// </summary>
    internal void AfterSystem(int order, long tick)
    {
        for (var i = 0; i < _watching.Count; i++)
        {
            var watch = _watching[i];
            if (watch.Present && watch.WrittenBy[order])
            {
                Compare(watch, tick, _world.GetSystem(order), _world.GetModule(order));
            }
        }
    }

    /// <summary>
    /// After the tick applied the spawns and removals its systems recorded: a watch whose entity is gone
    /// logs the removal and says nothing after it. The step that applied it is no system of the schedule, so
    /// the removal is named with the engine's own step.
    /// </summary>
    internal void AfterStructuralChanges(long tick)
    {
        for (var i = 0; i < _watching.Count; i++)
        {
            var watch = _watching[i];
            if (watch.Present && watch.Entity is not null)
            {
                Compare(watch, tick, _structuralChangeStep, _entitiesModule);
            }
        }
    }

    private static Spot[] EveryFieldOf(Component component, StoredValueKind[] kinds, EntityId entity)
    {
        var spots = new Spot[component.FieldCount];
        for (var field = 0; field < spots.Length; field++)
        {
            spots[field] = new Spot(
                component, kinds, Row: 0, field, entity, StateQuery.OfAField(component.Id, entity, field));
        }

        return spots;
    }

    private static Spot[] EveryColumnOf(TableStore table, StoredValueKind[] kinds, int row)
    {
        var spots = new Spot[table.ColumnCount];
        for (var column = 0; column < spots.Length; column++)
        {
            spots[column] = new Spot(
                table, kinds, row, column, Entity: default, StateQuery.OfAField(table.Id, row, column));
        }

        return spots;
    }

    private static StoredValue ValueIn(in Spot spot) => spot.Store is TableStore table
        ? StoredFields.ValueAt(table, spot.Kinds, spot.Field, spot.Row)
        : StoredFields.ValueOf((Component)spot.Store, spot.Kinds, spot.Field, spot.Entity);

    // A watch logs what changed as text, and the digits of a decimal number are worked out by whoever reads
    // an answer and never in this tier (determinism rule, "Tier L"): a watch has no reader to ask, so it says
    // so when it is set rather than at the tick that would log the change.
    private static void MustHoldNoDecimalNumber(StateQuery query, StoredValueKind[] kinds, NamespacedId store)
    {
        var field = query.Shape == StateQueryShape.Field
            ? (kinds[query.Field] is StoredValueKind.Binary64 or StoredValueKind.Binary32 ? query.Field : -1)
            : StoredFields.TheFirstDecimalIn(kinds);
        if (field >= 0)
        {
            throw Refused(
                query,
                FormattableString.Invariant(
                    $"store '{store}' holds decimal numbers in field {field}, which a watch cannot print"));
        }
    }

    private static ArgumentException Refused(StateQuery query, string reason) => new(
        FormattableString.Invariant($"Query '{query}' cannot be watched: {reason}."),
        nameof(query));

    private Watch OfWhatAStoreHolds(StateQuery query)
    {
        // The same answer to "what reads this" a state answer and a scenario claim get, so all three refuse
        // a query the world cannot answer in the same words.
        var store = WorldState.WhatAnswers(_world, query, StoresARefusalNames, out var whyNot)
            ?? throw Refused(query, whyNot!);

        return store is Component component
            ? OfOneComponent(component, query)
            : OfOneTableStore((TableStore)store, query);
    }

    private Watch OfOneTableStore(TableStore table, StateQuery query)
    {
        if (query.Row >= table.RowCount)
        {
            throw Refused(
                query,
                FormattableString.Invariant(
                    $"table store '{table.Id}' has no row {query.Row}: it has {table.RowCount} rows"));
        }

        // The column is one of the store's: a watch holds its index for as long as the world runs.
        if (query.Shape == StateQueryShape.Field)
        {
            _ = table.ColumnTypeAt(query.Field);
        }

        var kinds = StoredFields.TheKindsIn(table);
        MustHoldNoDecimalNumber(query, kinds, table.Id);

        return query.Shape == StateQueryShape.Field
            ? Watching(query, [new Spot(table, kinds, query.Row, query.Field, Entity: default, query)], entity: null)
            : Watching(query, EveryColumnOf(table, kinds, query.Row), entity: null);
    }

    private Watch OfOneComponent(Component component, StateQuery query)
    {
        var entity = TheLiveEntityIn(query);
        if (!component.Holds(entity))
        {
            throw Refused(
                query,
                FormattableString.Invariant($"store '{component.Id}' holds nothing of entity {entity}"));
        }

        if (query.Shape == StateQueryShape.Field)
        {
            _ = component.FieldTypeAt(query.Field);
        }

        var kinds = StoredFields.TheKindsIn(component);
        MustHoldNoDecimalNumber(query, kinds, component.Id);

        return query.Shape == StateQueryShape.Field
            ? Watching(query, [new Spot(component, kinds, Row: 0, query.Field, entity, query)], entity)
            : Watching(query, EveryFieldOf(component, kinds, entity), entity);
    }

    // What a watch on an entity alone reports: every field of every component the entity holds when the
    // watch is set, and then its removal. A component the entity is given later is not in it, so what the
    // watch reports is what it was asked for and cannot grow behind the caller's back.
    private Watch OfEverythingAnEntityHolds(StateQuery query)
    {
        var entity = TheLiveEntityIn(query);
        var spots = new List<Spot>();
        for (var order = 0; order < _world.StoreCount; order++)
        {
            if (_world.GetStore(order) is Component component && component.Holds(entity))
            {
                var kinds = StoredFields.TheKindsIn(component);
                MustHoldNoDecimalNumber(query, kinds, component.Id);
                spots.AddRange(EveryFieldOf(component, kinds, entity));
            }
        }

        return Watching(query, [.. spots], entity);
    }

    private EntityId TheLiveEntityIn(StateQuery query)
    {
        var entity = query.Entity!.Value;

        return _world.Entities.IsAlive(entity)
            ? entity
            : throw Refused(
                query,
                FormattableString.Invariant(
                    $"entity {entity} is not alive in this world, which has {_world.Entities.LiveCount} alive"));
    }

    private Watch Watching(StateQuery query, Spot[] spots, EntityId? entity)
    {
        var was = new StoredValue[spots.Length];
        for (var i = 0; i < spots.Length; i++)
        {
            was[i] = ValueIn(in spots[i]);
        }

        return new Watch(query, spots, was, entity, SystemsThatWrite(spots));
    }

    // Which systems a watch has to look after: those that declared one of its spots' stores to write.
    // Everything else the tick runs then costs the watch one test of a flag.
    private bool[] SystemsThatWrite(Spot[] spots)
    {
        var writes = new bool[_world.SystemCount];
        for (var order = 0; order < writes.Length; order++)
        {
            foreach (var spot in spots)
            {
                if (_world.SystemWrites(order, spot.Store))
                {
                    writes[order] = true;

                    break;
                }
            }
        }

        return writes;
    }

    private void Compare(Watch watch, long tick, NamespacedId system, NamespacedId module)
    {
        if (watch.Entity is { } entity && !_world.Entities.IsAlive(entity))
        {
            Log(new WatchedChange(
                tick, watch.Watched, watch.Watched, system, module, default, default, gone: true));
            watch.Present = false;

            return;
        }

        for (var i = 0; i < watch.Spots.Length; i++)
        {
            var now = ValueIn(in watch.Spots[i]);
            if (now != watch.Was[i])
            {
                Log(new WatchedChange(
                    tick, watch.Watched, watch.Spots[i].Changed, system, module, watch.Was[i], now, gone: false));
                watch.Was[i] = now;
            }
        }
    }

    private void Log(in WatchedChange change)
    {
        _logged[_next] = change;
        _next = _next + 1 == _logged.Length ? 0 : _next + 1;
        if (Count < _logged.Length)
        {
            Count++;
        }

        Logged++;
    }

    // One value a watch compares: where it is kept and the query that names it on its own.
    private readonly record struct Spot(
        IWorldStore Store,
        StoredValueKind[] Kinds,
        int Row,
        int Field,
        EntityId Entity,
        StateQuery Changed);

    // One watch: what it was set on, the values it compares, what each of them was when it last looked, and
    // which systems can move any of them.
    private sealed class Watch(
        StateQuery watched, Spot[] spots, StoredValue[] was, EntityId? entity, bool[] writtenBy)
    {
        internal StateQuery Watched { get; } = watched;

        internal Spot[] Spots { get; } = spots;

        internal StoredValue[] Was { get; } = was;

        /// <summary>The entity the watch follows, whose removal ends it; none for a watch on a table row.</summary>
        internal EntityId? Entity { get; } = entity;

        internal bool[] WrittenBy { get; } = writtenBy;

        /// <summary>Whether there is still anything to compare: false once the watched entity is gone.</summary>
        internal bool Present { get; set; } = true;
    }
}
