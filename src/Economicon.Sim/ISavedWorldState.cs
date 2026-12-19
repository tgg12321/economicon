// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A saved world's state as the world that takes it back reads it (<see cref="World.Restore(ISavedWorldState)"/>): every
/// store's byte form with its written mark, and the state that lives outside the stores - the tick, the
/// random root and the commands queued for ticks the saved world had not run (design section 6).
/// </summary>
/// <remarks>
/// A snapshot in <c>Economicon.Persistence</c> is one of these. The dependency rule puts persistence above
/// the simulation (design section 3), so a world cannot name a snapshot; it is restored from whatever can
/// answer these, and the restore itself stays where the stores are, which is what lets it refuse a saved
/// world that is not this world's before it changes any state.
/// </remarks>
public interface ISavedWorldState
{
    /// <summary>The number of the tick the saved world would have run next.</summary>
    public long Tick { get; }

    /// <summary>
    /// The saved world's random root. It is a build input and not state a restore replaces: a world built
    /// with another seed is refused, because every draw its systems take would differ from the saved run's.
    /// </summary>
    public WorldSeed Seed { get; }

    /// <summary>How many stores the saved state holds: every store of the saved world.</summary>
    public int StoreCount { get; }

    /// <summary>
    /// What the dense content IDs in the saved bytes mean: every def the saved world held, by the
    /// <c>pack:name</c> it was loaded under, or null when the saved state names no content. A dense integer
    /// means nothing outside the run that gave it, so this is the only thing that says which def a saved
    /// reference points at once a pack list has changed (design section 6).
    /// </summary>
    public IdTableSection? ContentNames { get; }

    /// <summary>
    /// The ID of the state's <paramref name="index"/>th store, in the saved world's own store order, which
    /// is whatever order the writer numbered its stores in and need not be the order a world holds its own
    /// (the order <see cref="World.GetStore(int)"/> and the hash trail walk). A restore pairs the two by
    /// these names, so this is what says which store each place of the state holds.
    /// </summary>
    public NamespacedId StoreIdAt(int index);

    /// <summary>
    /// The byte form of the state's <paramref name="index"/>th store, exactly what that store's
    /// <see cref="IStateStore.WriteBytes"/> wrote.
    /// </summary>
    public ReadOnlySpan<byte> StoreBytesAt(int index);

    /// <summary>
    /// Whether the state's <paramref name="index"/>th store was written since its last hash when it was
    /// saved: the mark the restored store takes back, so a loaded world hashes exactly what the saved world
    /// would have.
    /// </summary>
    public bool StoreWrittenMarkAt(int index);

    /// <summary>How many commands the saved state holds: those queued for ticks the saved world had not run.</summary>
    public int QueuedCommandCount { get; }

    /// <summary>
    /// The command that applies <paramref name="index"/>th: by target tick, then player slot, then sequence,
    /// which is the order the saved world's queue held them in.
    /// </summary>
    public Command GetQueuedCommand(int index);
}
