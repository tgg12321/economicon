// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// How a world takes a saved world's state back, so a loaded world holds what the saved one held and carries
/// on as it would have (design section 6). The restore lives here, where the stores are, because it has to
/// refuse a saved state that is not this world's before it changes any of them.
/// </summary>
public sealed partial class World
{
    // No place at all in the saved state: what a store of this world the save has not is left at.
    private const int NotSaved = -1;

    // For each store of this world, the place the saved state holds that store at, filled once per restore.
    // A saved state numbers its stores as whatever wrote it numbered them and carries the names beside them,
    // so the two numberings are paired by name here rather than taken to be the same (design section 6).
    // Kept from restore to restore, so a load past the first sizes nothing.
    private int[]? _savedOrder;

    /// <summary>
    /// Restores the world from <paramref name="saved"/>: every store's byte form and written mark, the tick,
    /// and the commands queued for ticks the saved world had not run. The world must be between two ticks,
    /// which is where a host loads. Everything the world held is replaced, the commands it had queued
    /// among them; its seed is a build input and is checked rather than replaced.
    /// </summary>
    /// <remarks>
    /// Nothing is changed until every store has been checked against its saved bytes, so a restore that is
    /// refused leaves the world exactly as it was. The hash trail is cleared, including ticks at or before
    /// the saved tick, just as for a fresh world restored from the same state: saved states hold no history.
    /// Until the next checkpoint, FinalStateHash gives the restored state's hash. The per-system times
    /// start afresh too; the log and metrics remain records of what this process did.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="saved"/> is null.</exception>
    /// <exception cref="ByteFormatException">
    /// The saved state is not of a world of these stores, naming the store and what differs: a store this
    /// world has not, a store the saved state has not, a store whose byte form or size differs, another
    /// random root, or commands this world's queue cannot take.
    /// </exception>
    /// <exception cref="InvalidOperationException">A tick of the world is running: a world is restored between two ticks.</exception>
    public void Restore(ISavedWorldState saved) => Restore(saved, []);

    /// <summary>
    /// Restores the world from <paramref name="saved"/>, whose stores were saved at the versions
    /// <paramref name="savedStoreVersions"/> gives, one per store in the saved state's own store order. A
    /// store saved at a version behind this world's is brought up to it by the migration steps its module
    /// registered before the world reads it. An empty span says the saved stores are at this world's own
    /// versions, which is every saved state written by this build.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="saved"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="savedStoreVersions"/> is neither empty nor one version per store of the saved state.
    /// </exception>
    /// <exception cref="ByteFormatException">
    /// What <see cref="Restore(ISavedWorldState)"/> refuses, and a store saved at a version this build cannot
    /// bring up: one newer than this build's store, one under 1, or one a step of the chain is missing for.
    /// </exception>
    /// <exception cref="InvalidOperationException">A tick of the world is running: a world is restored between two ticks.</exception>
    public void Restore(ISavedWorldState saved, ReadOnlySpan<int> savedStoreVersions)
    {
        ArgumentNullException.ThrowIfNull(saved);
        RefuseARestoreTheWorldCannotStart(saved, savedStoreVersions);
        var savedOrder = RefuseASavedStateThatIsNotOfThisWorld(saved);

        // Every store of this world has its place in the save now, so each version belongs to the store it
        // was saved beside and each store answers for its own bytes. Both are checked before any store is
        // read, so a save that goes wrong at the last store leaves every store as it was.
        var migrated = _storeVersions.BroughtUpToDate(saved, savedStoreVersions, savedOrder, _stores.All);
        RefuseStoresThatCannotBeRestoredFrom(saved, migrated, savedOrder);

        Tick = saved.Tick;

        // The ring of per-system times is of the ticks this world ran, and a loaded world has run none: what
        // it reports is its own ticks from here on, not the saved run's, which it has no times for.
        _nextTimedTick = 0;
        _timedTicksHeld = 0;

        _commandQueue.Clear();
        for (var at = 0; at < saved.QueuedCommandCount; at++)
        {
            _commandQueue.Submit(saved.GetQueuedCommand(at));
        }

        var stores = _stores.All;
        for (var at = 0; at < stores.Length; at++)
        {
            var store = stores[at];
            var bytes = BytesAt(saved, migrated, savedOrder, at);
            store.ReadBytes(bytes);
            HashTrail.RestoredFrom(at, bytes);
            if (!saved.StoreWrittenMarkAt(savedOrder[at]))
            {
                // A store read back is marked written, and the saved store was not: hashing it here makes
                // the hash it keeps the one its restored bytes give and leaves the mark clear, so the loaded
                // world's next hash tick records what the saved world's would have.
                store.Hash();
            }
        }

        HashTrail.ResetToWhatWasRestored();
    }

    // What is wrong with the call itself rather than with the saved state: the world is mid-tick, or the
    // versions given are not one per saved store.
    private void RefuseARestoreTheWorldCannotStart(ISavedWorldState saved, ReadOnlySpan<int> savedStoreVersions)
    {
        var versionsGiven = savedStoreVersions.Length;
        if (_running != NoSystem)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"System '{_schedule.IdAt(_running)}' asked to restore its world while tick {Tick} runs: a world is restored between two ticks, where no tick has half happened."));
        }

        if (versionsGiven != 0 && versionsGiven != saved.StoreCount)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"The saved world holds {saved.StoreCount} stores and {versionsGiven} versions were given for them: a restore is given one version per saved store, or none at all."),
                nameof(savedStoreVersions));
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

    private void RefuseStoresThatCannotBeRestoredFrom(
        ISavedWorldState saved, ReadOnlyMemory<byte>[]? migrated, ReadOnlySpan<int> savedOrder)
    {
        var stores = _stores.All;
        for (var at = 0; at < stores.Length; at++)
        {
            stores[at].CheckItCanBeRestoredFrom(BytesAt(saved, migrated, savedOrder, at));
        }
    }

    // The bytes the store at <paramref name="at"/> of this world is restored from: the saved state's own,
    // read at the place the save holds that store at, or what its migration steps made of them.
    private static ReadOnlySpan<byte> BytesAt(
        ISavedWorldState saved, ReadOnlyMemory<byte>[]? migrated, ReadOnlySpan<int> savedOrder, int at) =>
        migrated is null || migrated[at].IsEmpty ? saved.StoreBytesAt(savedOrder[at]) : migrated[at].Span;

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

    // A saved state this world cannot take is bytes that are not this world's state, which is the one
    // exception reading bytes back raises (design section 8). The byte is the start of the saved state,
    // because what a store's own bytes refuse is counted from the store's own start.
    private static ByteFormatException Refused(string what, string reason) =>
        new($"Restoring a world, reading {what}: {reason}.", 0, what);
}
