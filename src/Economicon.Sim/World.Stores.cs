// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a world holds, read off the world itself: its stores and the hashes they make. Apart from World.cs,
/// which runs the ticks, so neither file outgrows the length the guard scan allows.
/// </summary>
public sealed partial class World
{
    /// <summary>The store a module registered under <paramref name="id"/>.</summary>
    /// <exception cref="ArgumentException">No module registered a store under <paramref name="id"/>.</exception>
    public IStateStore GetStore(NamespacedId id) =>
        _stores.Find(id) ?? throw new ArgumentException($"The world has no store '{id}'.", nameof(id));

    /// <summary>
    /// How many stores the world holds: every table and component its modules registered, and its own store
    /// of entity IDs. Whatever lists a world's state walks them by <see cref="GetStore(int)"/>.
    /// </summary>
    public int StoreCount => _stores.All.Length;

    /// <summary>
    /// The store at <paramref name="order"/>, which is ordinal ID order whatever order the modules
    /// registered them in, so the same number names the same store in every run and on every machine.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="StoreCount"/>.
    /// </exception>
    public IStateStore GetStore(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, StoreCount);
        return _stores.All[order];
    }

    /// <summary>
    /// Whether the world fails a system that touches a store it did not declare: what its host built it
    /// with (<see cref="WorldBuilder.ChecksStoreAccess"/>).
    /// </summary>
    public bool ChecksStoreAccess => _access.Checks;

    /// <summary>
    /// How many ticks apart the world's hash ticks are: a tick whose number is a multiple of this is one,
    /// tick 0 first. What its host built it with (<see cref="WorldBuilder.HashInterval"/>).
    /// </summary>
    public int HashInterval { get; }

    /// <summary>Every store's hash at each of the world's latest hash ticks.</summary>
    public HashTrail HashTrail { get; }

    /// <summary>
    /// The world's state as one number: the hashes its stores had when its latest hash tick closed, combined
    /// in the <see cref="HashTrail"/>'s order. Two worlds that give the same number held the same store hashes
    /// at that tick; when they give different ones, the trail says at which tick and in which store they
    /// first differ.
    /// </summary>
    /// <exception cref="InvalidOperationException">The world has closed no hash tick yet.</exception>
    public ulong FinalStateHash() => HashTrail.HashOfTheLatestTick();

    /// <summary>
    /// The world's state as one number as it stands now: every store's hash combined in the
    /// <see cref="HashTrail"/>'s order, which is the number <see cref="FinalStateHash"/> gives when the
    /// latest hash tick is the tick that just closed. A host that has to name the state of a tick its
    /// <see cref="HashInterval"/> does not hash - the last tick of a run, or a tick a scenario asserts on -
    /// takes it with this. The trail is left exactly as it was, and nothing is allocated.
    /// </summary>
    public ulong StateHashNow() => HashTrail.HashOfTheStoresNow();
}
