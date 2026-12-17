// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The world's state as one number: the trail of its stores' hashes, how often it is taken, and the two
/// ways a host asks for it (design sections 4.4 and 6). What two runs are compared by, on one machine or on
/// two.
/// </summary>
public sealed partial class World
{
    /// <summary>
    /// How many ticks apart the world's checkpoints are, the ticks it records every store's hash at: a tick
    /// whose number is a multiple of this is one, tick 0 first. What its host built it with
    /// (<see cref="WorldBuilder.CheckpointInterval"/>).
    /// </summary>
    public int CheckpointInterval { get; }

    /// <summary>
    /// How many ticks apart the world hashes a store between its checkpoints, for a store no module gave an
    /// interval of its own (<see cref="WorldBuilder.StoreHashInterval"/>).
    /// </summary>
    public int StoreHashInterval { get; }

    /// <summary>
    /// Whether the world hashes every store at every tick whatever its interval
    /// (<see cref="WorldBuilder.HashesEveryStoreEveryTick"/>).
    /// </summary>
    public bool HashesEveryStoreEveryTick { get; }

    /// <summary>
    /// Every store's hash at each of the world's latest hash ticks. A tick that failed records none, so the
    /// trail of a faulted world ends at the last tick that finished (<see cref="Fault"/>).
    /// </summary>
    public HashTrail HashTrail { get; }

    /// <summary>
    /// The world's state as one number: the hashes its stores had when its latest hash tick closed, combined
    /// in the <see cref="HashTrail"/>'s order. Two worlds that give the same number held the same store hashes
    /// at that tick; when they give different ones, the trail says at which tick and in which store they
    /// first differ. After a restore, gives the restored state's hash until the next checkpoint closes. On a
    /// faulted world it gives the last finished tick's hash, not the partial state the failed tick left,
    /// which <see cref="StateHashNow"/> gives.
    /// </summary>
    /// <exception cref="InvalidOperationException">The world has closed no hash tick and no state has been restored.</exception>
    public ulong FinalStateHash() => HashTrail.HashOfTheLatestTick();

    /// <summary>
    /// The world's state as one number as it stands now: every store's hash combined in the
    /// <see cref="HashTrail"/>'s order, which is the number <see cref="FinalStateHash"/> gives when the
    /// latest hash tick is the tick that just closed. A host that has to name the state of a tick its
    /// <see cref="CheckpointInterval"/> does not record - the last tick of a run, or a tick a scenario asserts
    /// on - takes it with this. The trail is left exactly as it was, and nothing is allocated. On a faulted
    /// world it is the partial state of the failed tick, which is why it is not that world's
    /// <see cref="FinalStateHash"/> (<see cref="Fault"/>).
    /// </summary>
    public ulong StateHashNow() => HashTrail.HashOfTheStoresNow();

    /// <summary>
    /// Takes the hash of every store whose own interval falls on <paramref name="tick"/>, so a change is caught
    /// at the store's next hash and not only at the next checkpoint. A store no system has written since its
    /// last hash keeps the hash it has, however often it is asked for one.
    /// </summary>
    private void HashTheStoresDueAt(long tick)
    {
        var stores = _stores.All;
        for (var at = 0; at < stores.Length; at++)
        {
            if (tick % _storeHashIntervals[at] == 0)
            {
                stores[at].Hash();
            }
        }
    }
}
