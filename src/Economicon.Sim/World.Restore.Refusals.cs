// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a world refuses a saved state for, and how it pairs the save's stores with its own (design section
/// 6). All of it runs before any store, the tick or the queue has moved, so a world that refuses a save is
/// the world it was.
/// </summary>
public sealed partial class World
{
    // What is wrong with the call itself rather than with the saved state: the world is mid-tick, or the
    // versions given are not one per saved store.
    private void RefuseARestoreTheWorldCannotStart(ISavedWorldState saved, ReadOnlySpan<int> savedStoreVersions)
    {
        var versionsGiven = savedStoreVersions.Length;
        RefuseARestoreWhileATickRuns();
        if (versionsGiven != 0 && versionsGiven != saved.StoreCount)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"The saved world holds {saved.StoreCount} stores and {versionsGiven} versions were given for them: a restore is given one version per saved store, or none at all."),
                nameof(savedStoreVersions));
        }
    }

    // A world is loaded between two ticks, where no tick has half happened: both parts of a load say so,
    // because a host that checks a save while the world ticks would weigh it against state a tick is moving.
    private void RefuseARestoreWhileATickRuns()
    {
        if (_running != NoSystem)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"System '{_schedule.IdAt(_running)}' asked to restore its world while tick {Tick} runs: a world is restored between two ticks, where no tick has half happened."));
        }
    }

    // Everything a restore refuses, before a store, the tick or the queue has moved. Gives back where each
    // store of this world is in the saved state, which the rest of the restore reads the save through.
    private ReadOnlySpan<int> RefuseASavedStateThatIsNotOfThisWorld(ISavedWorldState saved)
    {
        if (saved.Seed.Value != Seed.Value)
        {
            throw Refused("World.Seed", FormattableString.Invariant(
                $"this world's random root is {Seed.Value} and the saved world's is {saved.Seed.Value}: every draw its systems take is keyed by it, so a world is restored into one built with the same one"));
        }

        var savedOrder = SavedOrderOfThisWorldsStores(saved);
        RefuseCommandsThisWorldsQueueCannotTake(saved);
        return savedOrder;
    }

    // Each store the saved state names, looked up among this world's by name: a save numbers its stores as
    // its writer did, and an older build, another writer or a world whose packs registered other stores
    // beside these need not have numbered them as this world does. A store either world has and the other
    // has not is named, so a save this world cannot take says which store it parts over.
    private ReadOnlySpan<int> SavedOrderOfThisWorldsStores(ISavedWorldState saved)
    {
        var stores = _stores.All;
        var savedOrder = _savedOrder ??= new int[stores.Length];
        savedOrder.AsSpan().Fill(NotSaved);
        for (var at = 0; at < saved.StoreCount; at++)
        {
            var theirs = saved.StoreIdAt(at);
            var ours = _stores.OrderOf(theirs);
            if (ours < 0)
            {
                throw Refused("World.Stores", Missing(theirs, "this world has not"));
            }

            if (savedOrder[ours] != NotSaved)
            {
                throw Refused("World.Stores", FormattableString.Invariant(
                    $"the saved world holds store '{theirs}' twice, at {savedOrder[ours]} and at {at}: a saved world holds each of its stores once"));
            }

            savedOrder[ours] = at;
        }

        for (var at = 0; at < savedOrder.Length; at++)
        {
            if (savedOrder[at] == NotSaved)
            {
                throw Refused("World.Stores", Missing(stores[at].Id, "the saved world has not"));
            }
        }

        return savedOrder;
    }

    private void RefuseStoresThatCannotBeRestoredFrom(SavedBytes bytes)
    {
        var stores = _stores.All;
        for (var at = 0; at < stores.Length; at++)
        {
            stores[at].CheckItCanBeRestoredFrom(bytes.Of(at));
        }
    }

    // A saved state carries the rows of every store and nothing about which components an archetype is made
    // of, so a saved world that grouped the same components into other archetypes than this world's shows only
    // in the entity IDs its components' rows are under: the components of one archetype hold a row for each of
    // its entities, and an entity has a row in one archetype alone. Both are checked here, where the rows have
    // been read out of the bytes and no store has taken them yet, so such a save is refused naming the stores
    // it parts over rather than loaded into a world holding other entities than the saved one did
    // (work/m2-saves/progress.md, T4).
    private void RefuseEntitiesGroupedIntoOtherArchetypes(SavedBytes bytes)
    {
        var tables = EntityTables.Tables;
        foreach (var table in tables)
        {
            RefuseAnArchetypeWhoseComponentsHoldOtherEntities(table, bytes);
        }

        // Each pair of tables once: a pair walks only its own two tables' rows, so the pairs of a world cost
        // one walk of all its rows for each table it has, not one walk per pair.
        for (var later = 1; later < tables.Length; later++)
        {
            for (var earlier = 0; earlier < later; earlier++)
            {
                RefuseAnEntityWithARowInTwoArchetypes(tables[earlier], tables[later], bytes);
            }
        }
    }

    private void RefuseAnArchetypeWhoseComponentsHoldOtherEntities(ArchetypeTable table, SavedBytes bytes)
    {
        var components = table.Components;
        var first = RestoredRowsOf(table, components[0], bytes);
        for (var at = 1; at < components.Length; at++)
        {
            var theirs = RestoredRowsOf(table, components[at], bytes);
            if (theirs.SequenceEqual(first))
            {
                continue;
            }

            var row = RowTheyPartAt(first, theirs);
            throw Refused("World.Entities", FormattableString.Invariant(
                $"stores '{components[0].Id}' and '{components[at].Id}' are components of one archetype of this world, and the saved world holds other entities in the one than in the other: at row {row} the first holds {Shown(first, row)} and the second {Shown(theirs, row)}. The components of an archetype hold a row for each of its entities, so the saved world grouped these components into archetypes this world has not"));
        }
    }

    // Both tables' rows are under ascending entity IDs, which reading the bytes checked, so one walk of the
    // two finds an entity that is in both.
    private void RefuseAnEntityWithARowInTwoArchetypes(
        ArchetypeTable earlier, ArchetypeTable later, SavedBytes bytes)
    {
        var ours = RestoredRowsOf(earlier, earlier.Components[0], bytes);
        var theirs = RestoredRowsOf(later, later.Components[0], bytes);
        var at = 0;
        var other = 0;
        while (at < ours.Length && other < theirs.Length)
        {
            if (ours[at].Slot == theirs[other].Slot)
            {
                throw Refused("World.Entities", FormattableString.Invariant(
                    $"the saved world holds entity {ours[at]} in the rows of store '{earlier.Components[0].Id}' and in those of store '{later.Components[0].Id}', which are archetypes this world keeps apart: an entity has a row in one archetype of a world, so the saved world grouped these components into archetypes this world has not"));
            }

            if (ours[at].Slot < theirs[other].Slot)
            {
                at++;
            }
            else
            {
                other++;
            }
        }
    }

    // A world's archetype rows are of entities its ID allocator handed out and has not taken back, and a saved
    // state holds the two in stores of their own: the rows under their entity IDs, and the allocator's reuse
    // counter for each slot, of which the even ones are the slots it holds free. Nothing in the format ties
    // them together, so a crafted state can hold rows for an entity the allocator counts as gone, which would
    // load into a world that hands the same ID out a second time and then holds two entities under it. Checked
    // here, where the rows have been read out of the bytes and no store has taken them yet
    // (work/m2-snapshots/progress.md, T6 follow-up).
    private void RefuseEntitiesTheSavedAllocatorDoesNotHoldAlive(SavedBytes bytes)
    {
        var ids = bytes.Of(_stores.OrderOf(new NamespacedId(EntityIdStore.StoreId)));
        var counters = EntityIdStore.ReuseCountersIn(ids);
        foreach (var table in EntityTables.Tables)
        {
            RefuseARowOfAnEntityTheAllocatorHasNot(table, counters, bytes);
        }
    }

    private void RefuseARowOfAnEntityTheAllocatorHasNot(
        ArchetypeTable table, ReadOnlySpan<uint> counters, SavedBytes bytes)
    {
        var component = table.Components[0];
        var rows = RestoredRowsOf(table, component, bytes);
        foreach (var entity in rows)
        {
            if (entity.Slot < counters.Length && counters[entity.Slot] == entity.Reuse)
            {
                continue;
            }

            throw Refused("World.Entities", FormattableString.Invariant(
                $"the saved world holds a row for entity {entity} in store '{component.Id}', and its store '{EntityIdStore.StoreId}' does not hold that entity alive: {WhatTheSavedAllocatorHolds(counters, entity)}. The rows of an archetype are of entities the world's ID allocator handed out and has not taken back, so these stores are not of one world"));
        }
    }

    private static string WhatTheSavedAllocatorHolds(ReadOnlySpan<uint> counters, EntityId entity) =>
        entity.Slot >= counters.Length
            ? FormattableString.Invariant(
                $"it had handed out {counters.Length} slots, which slot {entity.Slot} is past")
            : FormattableString.Invariant(
                $"its slot {entity.Slot} stands at reuse {counters[entity.Slot]}, and a slot at an even one is free");

    private ReadOnlySpan<EntityId> RestoredRowsOf(ArchetypeTable table, Component component, SavedBytes bytes) =>
        component.RestoredIdsIn(table, bytes.Of(_stores.OrderOf(component.Id)));

    // The first row the two hold other entities in, or the end of the shorter where one holds rows the other
    // has not: what the refusal names, so it says where the two part rather than only that they do.
    private static int RowTheyPartAt(ReadOnlySpan<EntityId> ours, ReadOnlySpan<EntityId> theirs)
    {
        var shared = int.Min(ours.Length, theirs.Length);
        for (var row = 0; row < shared; row++)
        {
            if (ours[row] != theirs[row])
            {
                return row;
            }
        }

        return shared;
    }

    private static string Shown(ReadOnlySpan<EntityId> rows, int row) =>
        row < rows.Length ? rows[row].ToString() : "no row";

    private void RefuseCommandsThisWorldsQueueCannotTake(ISavedWorldState saved)
    {
        var count = saved.QueuedCommandCount;
        if (count > _commandQueue.Capacity)
        {
            throw Refused("World.QueuedCommands", FormattableString.Invariant(
                $"the saved world had {count} commands queued, and this world's queue holds {_commandQueue.Capacity}"));
        }

        var payloadBytes = 0L;
        var before = (Tick: long.MinValue, Slot: int.MinValue, Sequence: long.MinValue);
        for (var at = 0; at < count; at++)
        {
            var command = saved.GetQueuedCommand(at);
            if (command.TargetTick < saved.Tick)
            {
                throw Refused("World.QueuedCommands", FormattableString.Invariant(
                    $"the saved world's command of type '{command.Type}' targets tick {command.TargetTick}, which it had already run: its next tick was {saved.Tick}"));
            }

            if (command.Payload.Length > _commandQueue.PayloadByteLimit)
            {
                throw Refused("World.QueuedCommands", FormattableString.Invariant(
                    $"the saved world's command of type '{command.Type}' for tick {command.TargetTick} carries {command.Payload.Length} payload bytes, over the {_commandQueue.PayloadByteLimit} a command of this world may carry"));
            }

            var here = (command.TargetTick, command.PlayerSlot, command.Sequence);
            if (here.CompareTo(before) <= 0)
            {
                throw Refused("World.QueuedCommands", FormattableString.Invariant(
                    $"the saved world's commands come in apply order, by target tick, then player slot, then sequence, and the command of type '{command.Type}' for tick {command.TargetTick} from player slot {command.PlayerSlot} with sequence {command.Sequence} does not come after the one before it"));
            }

            before = here;
            payloadBytes += command.Payload.Length;
        }

        if (payloadBytes > _commandQueue.PayloadByteCapacity)
        {
            throw Refused("World.QueuedCommands", FormattableString.Invariant(
                $"the saved world's {count} queued commands carry {payloadBytes} payload bytes together, and this world's queue holds {_commandQueue.PayloadByteCapacity}"));
        }
    }

    private static string Missing(NamespacedId store, string which) =>
        $"store '{store}' is one {which}: a world is restored from a saved world of the same stores";

    // The bytes a restore reads this world's stores from, passed together because every check of a restore
    // reads a store's bytes through all three: the saved state, the place it holds each store of this world at
    // and, for a store saved behind this build, what its migration steps made of the bytes it was saved as.
    private readonly ref struct SavedBytes(
        ISavedWorldState saved,
        ReadOnlyMemory<byte>[]? migrated,
        byte[]?[]? remapped,
        ReadOnlySpan<int> savedOrder)
    {
        private readonly ReadOnlyMemory<byte>[]? _migrated = migrated;
        private readonly byte[]?[]? _remapped = remapped;
        private readonly ReadOnlySpan<int> _savedOrder = savedOrder;

        // The bytes the store at `at` of this world is restored from: the copy whose references the remap put
        // on this run's content where it made one, and the saved or migrated bytes themselves where it did not.
        internal ReadOnlySpan<byte> Of(int at) =>
            _remapped?[at] is { } remapped ? remapped
            : _migrated is null || _migrated[at].IsEmpty ? saved.StoreBytesAt(_savedOrder[at])
            : _migrated[at].Span;
    }

    // A saved state this world cannot take is bytes that are not this world's state, which is the one
    // exception reading bytes back raises (design section 8). The byte is the start of the saved state,
    // because what a store's own bytes refuse is counted from the store's own start.
    private static ByteFormatException Refused(string what, string reason) =>
        new($"Restoring a world, reading {what}: {reason}.", 0, what);
}
