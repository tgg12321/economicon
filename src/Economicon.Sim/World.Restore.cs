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

    // The copies the remap rewrote the content references of, one per store that holds any and null for the
    // rest, and whether the remap has run for what was checked. The restore requires the mark, so a load that
    // skips the remap restores nothing rather than restoring another run's dense content IDs.
    private byte[]?[]? _checkedRemapped;

    // The same for the payloads of the commands the saved world had queued, one per queued command that
    // carries a content reference and null for the rest.
    private byte[]?[]? _checkedRemappedCommands;
    private bool _checkedWasRemapped;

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
    /// random root, or commands this world's queue cannot take. Also when the saved state refers to content
    /// the content loaded here has not, with <see cref="MissingContent.Reason"/> as its message: a game that
    /// wants the list itself loads through <see cref="RemapWhatWasChecked"/>.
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
        var missing = RemapWhatWasChecked();
        if (missing is not null)
        {
            throw new ByteFormatException(missing.Reason, 0, nameof(ContentRemap));
        }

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
        _checkedRemapped = null;
        _checkedRemappedCommands = null;
        _checkedWasRemapped = false;
        ArgumentNullException.ThrowIfNull(saved);
        RefuseARestoreTheWorldCannotStart(saved, savedStoreVersions);
        var savedOrder = RefuseASavedStateThatIsNotOfThisWorld(saved);

        // Every store of this world has its place in the save now, so each version belongs to the store it
        // was saved beside and each store answers for its own bytes. Both are checked before any store is
        // read, so a save that goes wrong at the last store leaves every store as it was.
        var migrated = _storeVersions.BroughtUpToDate(saved, savedStoreVersions, savedOrder, _stores.All);
        var bytes = new SavedBytes(saved, migrated, null, savedOrder);
        RefuseStoresThatCannotBeRestoredFrom(bytes);
        RefuseEntitiesGroupedIntoOtherArchetypes(bytes);
        RefuseEntitiesTheSavedAllocatorDoesNotHoldAlive(bytes);
        _checkedSaved = saved;
        _checkedMigrated = migrated;
    }

    // The commands the saved world had queued, each as the payload the remap rewrote where it rewrote one.
    private void RestoreTheQueue(ISavedWorldState saved)
    {
        _commandQueue.Clear();
        for (var at = 0; at < saved.QueuedCommandCount; at++)
        {
            var command = saved.GetQueuedCommand(at);
            _commandQueue.Submit(_checkedRemappedCommands?[at] is { } remapped
                ? new Command(
                    command.Type, command.PlayerSlot, command.TargetTick, command.Sequence, remapped)
                : command);
        }
    }

    /// <summary>
    /// Puts the content references of the saved state <see cref="CheckARestoreFrom"/> weighed on this run's
    /// dense content IDs, changing nothing of the world: a saved state names the content behind each of its
    /// numbers, and a run that loads other packs numbers that content otherwise (design section 4.3). What
    /// this rewrites is the load's own copy of the saved bytes, which
    /// <see cref="RestoreWhatWasChecked"/> then reads, so a remap that is refused leaves the world exactly as
    /// it was and it carries on ticking. A host runs this on its loading worker, between the check and the
    /// restore; it costs the thread that advances the world nothing.
    /// </summary>
    /// <remarks>
    /// A save whose content is numbered as this run numbers it and one that names no content are rewritten
    /// nothing: the load reads the saved bytes themselves. A world over no content at all is not one of
    /// those; it needs every reference the save holds listed as missing.
    /// </remarks>
    /// <returns>
    /// What the saved state refers to and the content loaded here has not, or null when every reference it
    /// holds was put on this run's numbering. A list means nothing of the world has changed and nothing can
    /// be restored from this save: <see cref="RestoreWhatWasChecked"/> refuses until another is checked.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Nothing has been checked for this world to be restored from.
    /// </exception>
    /// <exception cref="ByteFormatException">
    /// The saved content names are not one name per dense ID from zero, or a reference names content the
    /// saved state does not number.
    /// </exception>
    /// <param name="forTicksToCome">
    /// The commands the save was holding for ticks that have not come, whose payloads are put on this run's
    /// numbering too and are counted in what is missing; none where the save was of a world nobody was
    /// playing. They are rewritten where they lie, once the whole save is known to be restorable: a save's
    /// own copy of them is what a load holds, and a refused load lets it go unread.
    /// </param>
    public MissingContent? RemapWhatWasChecked(ISavedCommandsToCome? forTicksToCome = null)
    {
        var saved = _checkedSaved
            ?? throw new InvalidOperationException(
                "A world was asked to remap what was checked and nothing has been checked for it: a load "
                + "weighs the saved state against the world first, which is what the loading worker does.");

        // Nothing of the check is left standing until the whole remap is through, so a refused remap is a
        // restore that cannot be applied rather than one applied to half-rewritten bytes.
        _checkedSaved = null;
        var remap = ContentRemap.NeededFor(saved.ContentNames, Defs);
        if (remap is null)
        {
            _checkedSaved = saved;
            _checkedWasRemapped = true;
            return null;
        }

        var remapped = WhatTheRemapRewrote(remap, saved);
        var remappedCommands = WhatTheRemapRewroteInTheQueue(remap, saved);
        var remappedToCome = forTicksToCome is null
            ? []
            : WhatTheRemapRewroteInTheCommandsToCome(remap, forTicksToCome);

        var missing = remap.WhatIsMissing();
        if (missing is not null)
        {
            // Every store and every command, queued or still to come, was walked, so the list is the whole of
            // what is missing; the rewritten copies go, since a save whose references cannot all be put right
            // restores none of them.
            _checkedMigrated = null;
            return missing;
        }

        if (forTicksToCome is not null)
        {
            PutTheCommandsToComeOnThisRun(forTicksToCome, remappedToCome);
        }

        _checkedRemapped = remapped;
        _checkedRemappedCommands = remappedCommands;
        _checkedSaved = saved;
        _checkedWasRemapped = true;
        return null;
    }

    // A copy of the saved bytes of each store that holds content references, with its references put on this
    // run's numbering: the saved bytes are the save's own and the migrated bytes are read-only, so the
    // rewrite works on a copy, one per such store and nothing per reference.
    private byte[]?[] WhatTheRemapRewrote(ContentRemap remap, ISavedWorldState saved)
    {
        var savedOrder = _savedOrder!.AsSpan();
        var bytes = new SavedBytes(saved, _checkedMigrated, null, savedOrder);
        var stores = _stores.All;
        var remapped = new byte[]?[stores.Length];
        for (var at = 0; at < stores.Length; at++)
        {
            if (stores[at].HoldsContentReferences)
            {
                remapped[at] = bytes.Of(at).ToArray();
                stores[at].RemapContentReferences(remapped[at], remap);
            }
        }

        return remapped;
    }

    // A copy of the payload of each queued command that carries a content reference, with its references put
    // on this run's numbering: a command queued for a tick the saved world had not run is its payload as the
    // saving run numbered its content, and replaying it as it lies would act on whatever this run gives that
    // number (goal.md, "Command log remapped"). Nothing is copied per reference, and nothing at all for a
    // command whose input holds none.
    private byte[]?[] WhatTheRemapRewroteInTheQueue(ContentRemap remap, ISavedWorldState saved)
    {
        var remapped = new byte[]?[saved.QueuedCommandCount];
        for (var at = 0; at < remapped.Length; at++)
        {
            remapped[at] = WhatTheRemapRewroteIn(remap, saved.GetQueuedCommand(at));
        }

        return remapped;
    }

    // The same for the commands the save was holding for ticks that have not come, which the host submits
    // after the load: they were written as the saving run numbered its content just as a queued command was,
    // and the first of them to replay would otherwise act on whatever this run gives that number.
    private byte[]?[] WhatTheRemapRewroteInTheCommandsToCome(ContentRemap remap, ISavedCommandsToCome toCome)
    {
        var remapped = new byte[]?[toCome.CommandCount];
        for (var at = 0; at < remapped.Length; at++)
        {
            remapped[at] = WhatTheRemapRewroteIn(remap, toCome.GetCommand(at));
        }

        return remapped;
    }

    // One saved command's payload with its content references put on this run's numbering, or none where this
    // world finds no reference in it. A type no module of this world registered is left as it is: the tick
    // that would apply it rejects it instead (CommandRejections.NoSuchCommandType), so it never acts on
    // content, and this world has no input to say where references in its bytes would be.
    private byte[]? WhatTheRemapRewroteIn(ContentRemap remap, in Command command)
    {
        if (RegisteredCommandType(command.Type) is not { ContentReferencesAt.Length: > 0 } type)
        {
            return null;
        }

        var payload = command.Payload.ToArray();
        remap.RewriteCommandPayload(payload, type.ContentReferencesAt, command.Type);
        return payload;
    }

    // The commands for ticks that have not come are rewritten where they lie, once the whole save is known to
    // be restorable, since they are handed back to the host rather than restored into the world.
    private static void PutTheCommandsToComeOnThisRun(ISavedCommandsToCome toCome, byte[]?[] rewritten)
    {
        for (var at = 0; at < rewritten.Length; at++)
        {
            if (rewritten[at] is { } payload)
            {
                toCome.ReplacePayload(at, payload);
            }
        }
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

        RefuseARestoreOfWhatWasNotRemapped();
        RefuseARestoreWhileATickRuns();
        var savedOrder = _savedOrder!.AsSpan();
        var bytes = new SavedBytes(saved, _checkedMigrated, _checkedRemapped, savedOrder);
        Tick = saved.Tick;

        // The ring of per-system times is of the ticks this world ran, and a loaded world has run none: what
        // it reports is its own ticks from here on, not the saved run's, which it has no times for.
        _nextTimedTick = 0;
        _timedTicksHeld = 0;

        RestoreTheQueue(saved);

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
        _checkedRemapped = null;
        _checkedRemappedCommands = null;
        _checkedWasRemapped = false;

        // Last, and only once every refusal has passed: a restore that was refused leaves a faulted world
        // faulted, and this is the one thing that takes a failed tick's writes back, so it is also the one
        // way off a fault.
        _fault = null;
    }

    // The restore reads the bytes the remap left, so it runs only after one: a load that went from the check
    // straight to here would otherwise restore the saved run's dense content IDs as this run's.
    private void RefuseARestoreOfWhatWasNotRemapped()
    {
        if (!_checkedWasRemapped)
        {
            throw new InvalidOperationException(
                "A world was asked to restore what was checked and its saved content references have not been "
                + "put on this run's content: a load remaps them between the check and the restore, which is "
                + "what RemapWhatWasChecked does.");
        }
    }
}
