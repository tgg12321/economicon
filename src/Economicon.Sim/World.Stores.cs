// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a world holds, read off the world itself: its stores. Apart from World.cs, so neither file outgrows
/// the length the guard scan allows; the hashes the stores make are in World.Hashes.cs.
/// </summary>
public sealed partial class World
{
    /// <summary>
    /// The store a module registered under <paramref name="id"/>. On a faulted world it holds what the failed
    /// tick wrote before a system of it threw: the partial state of that tick (<see cref="Fault"/>).
    /// </summary>
    /// <exception cref="ArgumentException">No module registered a store under <paramref name="id"/>.</exception>
    public IStateStore GetStore(NamespacedId id) =>
        _stores.Find(id) ?? throw new ArgumentException($"The world has no store '{id}'.", nameof(id));

    /// <summary>
    /// The stores of the world that hold decimal numbers, by <c>pack:name</c>, in the ordinal ID order of
    /// <see cref="GetStore(int)"/>; empty for a world whose state is whole numbers only. A world with one of
    /// them gives the same results only on the machine and build that ran it (design section 5), so a host
    /// that means to run a world in lockstep reads this before it starts the session.
    /// </summary>
    public ReadOnlySpan<NamespacedId> StoresOfDecimalNumbers => _stores.OfDecimalNumbers;

    /// <summary>
    /// How many stores the world holds: every table and component its modules registered, and its own store
    /// of entity IDs. Whatever lists a world's state walks them by <see cref="GetStore(int)"/>.
    /// </summary>
    public int StoreCount => _stores.All.Length;

    /// <summary>
    /// The store at <paramref name="order"/>, which is ordinal ID order whatever order the modules
    /// registered them in, so the same number names the same store in every run and on every machine. It is
    /// also the order of the <see cref="HashTrail"/>'s entries, and the order a snapshot lists the stores
    /// in, so a snapshot needs no closed hash tick to find them.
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
    /// The version the store at <paramref name="order"/> holds its values at: what its module gave it
    /// (<see cref="ModuleBuilder.VersionStore"/>), or 1 for a store no module versioned. A save records it
    /// beside the store's bytes, and loading a save that holds the store at an older version runs the
    /// module's steps up to this version (design section 6).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="StoreCount"/>.
    /// </exception>
    public int StoreVersionAt(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, StoreCount);
        return _storeVersions.At(order);
    }

    /// <summary>
    /// Whether the world fails a system that touches a store it did not declare: what its host built it
    /// with (<see cref="WorldBuilder.ChecksStoreAccess"/>).
    /// </summary>
    public bool ChecksStoreAccess => _access.Checks;
}
