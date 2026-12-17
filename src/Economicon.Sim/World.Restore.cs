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

    // The saved state a checked restore holds, and what its migration steps made of the stores saved behind
    // this build, from the check until the restore applies them. A world is loaded once at a time, so one of
    // each is enough; both are let go at the restore, which is what keeps a loaded save's bytes from being
    // held for as long as the world lives.
    private ISavedWorldState? _checkedSaved;
    private ReadOnlyMemory<byte>[]? _checkedMigrated;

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
    /// start afresh too; the log and metrics remain records of what this process did. A world whose tick
    /// failed is no longer faulted once this returns: the restore has put back the state that tick wrote
    /// over, so <see cref="Fault"/> gives none and the world runs on.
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
        CheckARestoreFrom(saved, savedStoreVersions);
        RestoreWhatWasChecked();
    }

    /// <summary>
    /// Weighs <paramref name="saved"/> against this world without changing anything of it: everything a
    /// restore refuses is refused here, the stores of the save are paired with this world's by name, and a
    /// store saved behind this build has its migration steps run. What this leaves behind is applied by
    /// <see cref="RestoreWhatWasChecked"/>, which is all a restore then costs the thread that advances the
    /// world. A host hands this to its loading worker (design section 6); the world must be parked between
    /// two ticks for as long as a load runs, since the stores answer for their own bytes here.
    /// </summary>
    /// <remarks>
    /// One load at a time: a second check throws away whatever the one before it left unapplied.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="saved"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="savedStoreVersions"/> is neither empty nor one version per store of the saved state.
    /// </exception>
    /// <exception cref="ByteFormatException">What <see cref="Restore(ISavedWorldState, ReadOnlySpan{int})"/> refuses.</exception>
    /// <exception cref="InvalidOperationException">A tick of the world is running.</exception>
    public void CheckARestoreFrom(ISavedWorldState saved, ReadOnlySpan<int> savedStoreVersions)
    {
        _checkedSaved = null;
        _checkedMigrated = null;
        ArgumentNullException.ThrowIfNull(saved);
        RefuseARestoreTheWorldCannotStart(saved, savedStoreVersions);
        var savedOrder = RefuseASavedStateThatIsNotOfThisWorld(saved);

        // Every store of this world has its place in the save now, so each version belongs to the store it
        // was saved beside and each store answers for its own bytes. Both are checked before any store is
        // read, so a save that goes wrong at the last store leaves every store as it was.
        var migrated = _storeVersions.BroughtUpToDate(saved, savedStoreVersions, savedOrder, _stores.All);
        var bytes = new SavedBytes(saved, migrated, savedOrder);
        RefuseStoresThatCannotBeRestoredFrom(bytes);
        RefuseEntitiesGroupedIntoOtherArchetypes(bytes);
        RefuseEntitiesTheSavedAllocatorDoesNotHoldAlive(bytes);
        _checkedSaved = saved;
        _checkedMigrated = migrated;
    }

    /// <summary>
    /// Puts the world back from the saved state <see cref="CheckARestoreFrom"/> weighed: every store's byte
    /// form and written mark, the tick, and the commands queued for ticks the saved world had not run. This
    /// is the one part of a load the thread that advances the world runs, between two ticks.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Nothing has been checked for this world to be restored from, or a tick of the world is running.
    /// </exception>
    public void RestoreWhatWasChecked()
    {
        var saved = _checkedSaved
            ?? throw new InvalidOperationException(
                "A world was asked to restore what was checked and nothing has been checked for it: a load "
                + "weighs the saved state against the world first, which is what the loading worker does.");

        RefuseARestoreWhileATickRuns();
        var savedOrder = _savedOrder!.AsSpan();
        var bytes = new SavedBytes(saved, _checkedMigrated, savedOrder);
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
            var storeBytes = bytes.Of(at);
            store.ReadBytes(storeBytes);
            HashTrail.RestoredFrom(at, storeBytes);
            if (!saved.StoreWrittenMarkAt(savedOrder[at]))
            {
                // A store read back is marked written, and the saved store was not: hashing it here makes
                // the hash it keeps the one its restored bytes give and leaves the mark clear, so the loaded
                // world's next hash tick records what the saved world's would have.
                store.Hash();
            }
        }

        HashTrail.ResetToWhatWasRestored();
        _checkedSaved = null;
        _checkedMigrated = null;

        // Last, and only once every refusal has passed: a restore that was refused leaves a faulted world
        // faulted, and this is the one thing that takes a failed tick's writes back, so it is also the one
        // way off a fault.
        _fault = null;
    }
}
