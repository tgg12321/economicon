// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The command buffer of one world: the spawns and removals its systems have recorded and the world has
/// still to apply (design section 4.4). Recording changes nothing a system can see; the world applies the
/// lot at <see cref="SystemPhase.ApplyStructuralChanges"/>, sorted by (system order, entity ID, sequence), so
/// the result never depends on the order the commands were recorded in. Its lists are kept from tick to
/// tick, so a tick that records no more than an earlier one allocates nothing.
/// </summary>
internal sealed class EntityCommands
{
    // What a list that started empty grows to first.
    private const int FirstCommands = 16;

    // A command's sort key is one number (work/m1-entities/progress.md, T5): the recording system's place
    // in the run order above bit 32, then the spawn mark, then the removed entity's slot or, for a spawn,
    // how many commands the tick had recorded before it. So a system's removals come in ascending entity
    // ID order (live IDs differ in their slots) and its spawns after them, in the order it recorded them.
    private const int OrderShift = 33;
    private const ulong SpawnMark = 1UL << 32;

    private readonly EntityTables _tables;
    private readonly EntityIdStore _idStore;
    private readonly EntityIdAllocator _ids;
    private readonly int _appliedBefore;

    // Whether the world checks store access. Asked before a removal looks up the entity's components, so a
    // world that does not check pays one comparison a command for it.
    private readonly bool _checksAccess;

    private ulong[] _keys;
    private EntityCommand[] _commands;
    private int _count;

    // The batch the tables take, filled as the sorted commands are applied.
    private EntityId[] _removed;
    private StagedSpawn[] _spawned;
    private EntityId[] _spawnedIds;

    /// <summary>
    /// The buffer of the world whose entities live in <paramref name="tables"/> under the IDs of
    /// <paramref name="idStore"/>, with room for <paramref name="startingCommands"/> spawns and as many removals
    /// before it grows. The world applies it before it runs the system at <paramref name="appliedBefore"/>
    /// in its run order, so that system and the ones after it may record nothing. With
    /// <paramref name="checksAccess"/>, a command is refused unless the system now running declared every
    /// component of the entity to write.
    /// </summary>
    internal EntityCommands(
        EntityTables tables, EntityIdStore idStore, int appliedBefore, int startingCommands, bool checksAccess)
    {
        _checksAccess = checksAccess;
        _tables = tables;
        _idStore = idStore;
        _ids = idStore.Ids;
        _appliedBefore = appliedBefore;
        var commands = checked(startingCommands * 2);
        _keys = new ulong[commands];
        _commands = new EntityCommand[commands];
        _removed = new EntityId[commands];
        _spawned = new StagedSpawn[commands];
        _spawnedIds = new EntityId[commands];
    }

    /// <summary>Whether no spawn and no removal is waiting to be applied: true at every tick boundary.</summary>
    internal bool NoneRecorded => _count == 0;

    /// <summary>Records the spawn of an entity of <paramref name="archetype"/>, every component zero.</summary>
    /// <exception cref="ArgumentException"><paramref name="archetype"/> was registered for another world.</exception>
    /// <exception cref="InvalidOperationException">
    /// The system runs after the world applied the tick's spawns and removals.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks, and the system did not declare every component of the archetype to write.
    /// </exception>
    internal NewEntity Spawn(scoped in SystemContext recorder, Archetype archetype)
    {
        ArgumentNullException.ThrowIfNull(archetype);
        if (archetype.Tables != _tables)
        {
            throw new ArgumentException(
                "An entity cannot be spawned with this archetype: it was registered for another world. A "
                + "module registers its archetypes again for every world it is in.",
                nameof(archetype));
        }

        RefuseRecordingTooLateOrInAChunk(in recorder, "spawn");
        if (_checksAccess)
        {
            CheckRecording("spawns", archetype.Components);
        }

        var staged = _tables.Stage(archetype);
        Record(KeyOf(in recorder) | SpawnMark | (uint)_count, new EntityCommand(staged));
        return new NewEntity(_tables, staged);
    }

    /// <summary>Records the removal of <paramref name="entity"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="entity"/> is not alive.</exception>
    /// <exception cref="InvalidOperationException">
    /// The system runs after the world applied the tick's spawns and removals.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks, and the system did not declare every component the entity has to write.
    /// </exception>
    internal void Remove(in SystemContext recorder, EntityId entity)
    {
        RefuseRecordingTooLateOrInAChunk(in recorder, "remove");
        if (!_ids.IsAlive(entity))
        {
            ThrowNotAlive(in recorder, entity);
        }

        if (_checksAccess)
        {
            CheckRecording("removes", _tables.ComponentsOf(entity));
        }

        Record(KeyOf(in recorder) | (uint)entity.Slot, new EntityCommand(entity));
    }

    /// <summary>
    /// Applies everything recorded since the last call, in the sorted order, and empties the buffer: the
    /// allocator takes the removed IDs back and hands out the new ones, and the tables take the batch.
    /// </summary>
    internal void Apply()
    {
        if (_count == 0)
        {
            return;
        }

        var keys = _keys.AsSpan(0, _count);
        var commands = _commands.AsSpan(0, _count);
        keys.Sort(commands);

        var removed = 0;
        var spawned = 0;
        for (var i = 0; i < commands.Length; i++)
        {
            if ((keys[i] & SpawnMark) != 0)
            {
                _spawned[spawned] = commands[i].Spawned;
                _spawnedIds[spawned++] = _ids.Allocate();
                continue;
            }

            // Every removal was of a live entity when it was recorded, and nothing but this loop has taken
            // an ID back since: one that is not alive now was removed by an earlier command of this batch,
            // and removing an entity twice removes it once.
            var entity = commands[i].Removed;
            if (_ids.IsAlive(entity))
            {
                _ids.Remove(entity);
                _removed[removed++] = entity;
            }
        }

        _count = 0;

        // Every command hands an ID out or takes one back, so a tick that applied any wrote the IDs' store.
        _idStore.MarkWritten();
        _tables.Apply(_removed.AsSpan(0, removed), _spawned.AsSpan(0, spawned), _spawnedIds.AsSpan(0, spawned));
    }

    /// <summary>
    /// Drops what the tick recorded and never applied, which <see cref="World.Advance"/> does for a tick
    /// that threw: the spawns and removals of a tick that did not happen are not the next tick's to apply,
    /// and the tick a restored world runs again records its own. What the tick had already written to a store
    /// stays written; nothing short of a restore takes a failed tick's writes back.
    /// </summary>
    internal void DropTheFailedTicksRecords()
    {
        _count = 0;
        _tables.DropStaged();
    }

    // When the command is recorded and not when it is applied (work/m1-entities/progress.md, T7): the
    // system that recorded it is the one running, so the failure is in its own run.
    private static void CheckRecording(string act, ReadOnlySpan<Component> components)
    {
        foreach (var component in components)
        {
            component.CheckRecording(act);
        }
    }

    // A command's sort key is its system's place in the run order and, for a spawn, how many commands came
    // before it: recorded from chunks on several threads, that count would follow whichever thread came
    // first, and so would the IDs the spawns get (work/m1-jobs/progress.md, the merge of m1-entities). A
    // chunk is refused rather than given a buffer of its own, because nothing records from one yet; asked
    // of the scheduler, so the refusal is the same with any number of threads, the calling thread's chunks
    // among them.
    private void RefuseRecordingTooLateOrInAChunk(scoped in SystemContext recorder, string act)
    {
        if (recorder.Order >= _appliedBefore)
        {
            ThrowRecordedTooLate(in recorder, act);
        }

        if (recorder.Jobs.RunsAChunkOnThisThread())
        {
            ThrowRecordedInAChunk(in recorder, act);
        }
    }

    private static ulong KeyOf(in SystemContext recorder) => (ulong)recorder.Order << OrderShift;

    private void Record(ulong key, EntityCommand command)
    {
        if (_count == _keys.Length)
        {
            var grown = int.Max(FirstCommands, checked(_keys.Length * 2));
            Array.Resize(ref _keys, grown);
            Array.Resize(ref _commands, grown);
            Array.Resize(ref _removed, grown);
            Array.Resize(ref _spawned, grown);
            Array.Resize(ref _spawnedIds, grown);
        }

        _keys[_count] = key;
        _commands[_count++] = command;
    }

    [DoesNotReturn]
    private static void ThrowRecordedTooLate(in SystemContext recorder, string act) =>
        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"System '{recorder.System}' cannot {act} an entity in tick {recorder.Tick}: it runs after the world has applied the tick's spawns and removals ({SystemPhase.ApplyStructuralChanges}). A system of an earlier phase records them."));

    [DoesNotReturn]
    private static void ThrowRecordedInAChunk(in SystemContext recorder, string act) =>
        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"System '{recorder.System}' cannot {act} an entity from inside a chunk in tick {recorder.Tick}: chunks run on several threads in no fixed order, so the order of what they recorded would differ from run to run. Record spawns and removals on the system's own thread, before or after its parallel call; a chunk can hand back what to record through an ordered reduction (JobScheduler.Reduce)."));

    [DoesNotReturn]
    private static void ThrowNotAlive(in SystemContext recorder, EntityId entity) =>
        throw new ArgumentException(
            FormattableString.Invariant(
                $"System '{recorder.System}' cannot remove entity {entity} in tick {recorder.Tick}: it is not alive. It was removed in an earlier tick, it was never spawned, or it belongs to another world."),
            nameof(entity));
}
