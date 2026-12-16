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
    public void Restore(ISavedWorldState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (_running != NoSystem)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"System '{_schedule.IdAt(_running)}' asked to restore its world while tick {Tick} runs: a world is restored between two ticks, where no tick has half happened."));
        }

        RefuseASavedStateThatIsNotOfThisWorld(saved);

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
            store.ReadBytes(saved.StoreBytesAt(at));
            if (!saved.StoreWrittenMarkAt(at))
            {
                // A store read back is marked written, and the saved store was not: hashing it here makes
                // the hash it keeps the one its restored bytes give and leaves the mark clear, so the loaded
                // world's next hash tick records what the saved world's would have.
                store.Hash();
            }
        }

        HashTrail.ResetTo(saved);

        // Last, and only once every refusal above has passed: a restore that was refused leaves a faulted
        // world faulted, and this is the one thing that takes a failed tick's writes back, so it is also the
        // one way off a fault.
        _fault = null;
    }

    // Everything a restore refuses, before a store, the tick or the queue has moved.
    private void RefuseASavedStateThatIsNotOfThisWorld(ISavedWorldState saved)
    {
        if (saved.Seed.Value != Seed.Value)
        {
            throw Refused("World.Seed", FormattableString.Invariant(
                $"this world's random root is {Seed.Value} and the saved world's is {saved.Seed.Value}: every draw its systems take is keyed by it, so a world is restored into one built with the same one"));
        }

        RefuseStoresThatAreNotTheSavedWorlds(saved);
        RefuseCommandsThisWorldsQueueCannotTake(saved);
    }

    // The world's stores and the saved world's, walked together: both lists are in ordinal ID order, so the
    // first place they differ names the one store that is in one of them and not the other.
    private void RefuseStoresThatAreNotTheSavedWorlds(ISavedWorldState saved)
    {
        var stores = _stores.All;
        for (var at = 0; at < int.Max(stores.Length, saved.StoreCount); at++)
        {
            if (at == saved.StoreCount)
            {
                throw Refused("World.Stores", Missing(stores[at].Id, "the saved world has not"));
            }

            if (at == stores.Length)
            {
                throw Refused("World.Stores", Missing(saved.StoreIdAt(at), "this world has not"));
            }

            var ours = stores[at].Id;
            var theirs = saved.StoreIdAt(at);
            if (ours != theirs)
            {
                throw Refused(
                    "World.Stores",
                    ours < theirs ? Missing(ours, "the saved world has not") : Missing(theirs, "this world has not"));
            }
        }

        // The IDs line up, so each store answers for its own bytes. Checked before any of them is read, so
        // bytes that go wrong at the last store leave every store as it was.
        for (var at = 0; at < stores.Length; at++)
        {
            stores[at].CheckItCanBeRestoredFrom(saved.StoreBytesAt(at));
        }
    }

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
