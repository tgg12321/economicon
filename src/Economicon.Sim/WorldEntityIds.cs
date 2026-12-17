// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>The entity ID allocator of a world, whose mutations invalidate its store's cached hash.</summary>
public sealed class WorldEntityIds
{
    // Named where a host writes them, not where they are declared, so the refusal quotes the call it made.
    private const string AllocateCall = nameof(World.Entities) + "." + nameof(Allocate);
    private const string RemoveCall = nameof(World.Entities) + "." + nameof(Remove);
    private const string RestoreCall = nameof(World.Entities) + "." + nameof(Restore);

    private readonly World _world;
    private readonly EntityIdStore _store;

    // Keep public mutation available to hosts and mods (option a), but mark every successful mutation at
    // its source, like TableStore.Write. The Core allocator is sealed and has no write notification, so
    // this facade keeps its raw reference internal and costs no allocation per mutation or hash.
    internal WorldEntityIds(World world, EntityIdStore store)
    {
        _world = world;
        _store = store;
    }

    /// <inheritdoc cref="EntityIdAllocator.LiveCount"/>
    public int LiveCount => _store.Ids.LiveCount;

    /// <inheritdoc cref="EntityIdAllocator.MaximumLiveIds"/>
    public int MaximumLiveIds => _store.Ids.MaximumLiveIds;

    /// <inheritdoc cref="EntityIdAllocator.ReuseCounters"/>
    public ReadOnlySpan<uint> ReuseCounters => _store.Ids.ReuseCounters;

    /// <inheritdoc cref="EntityIdAllocator.Allocate"/>
    /// <exception cref="WorldFaultedException">A tick of the world failed.</exception>
    public EntityId Allocate()
    {
        _world.ThrowIfFaulted(AllocateCall);
        var id = _store.Ids.Allocate();
        _store.MarkWritten();
        return id;
    }

    /// <inheritdoc cref="EntityIdAllocator.Remove"/>
    /// <exception cref="WorldFaultedException">A tick of the world failed.</exception>
    public void Remove(EntityId id)
    {
        _world.ThrowIfFaulted(RemoveCall);
        _store.Ids.Remove(id);
        _store.MarkWritten();
    }

    /// <inheritdoc cref="EntityIdAllocator.IsAlive"/>
    public bool IsAlive(EntityId id) => _store.Ids.IsAlive(id);

    /// <inheritdoc cref="EntityIdAllocator.CopyFreeSlots"/>
    public int CopyFreeSlots(Span<int> destination) => _store.Ids.CopyFreeSlots(destination);

    /// <inheritdoc cref="EntityIdAllocator.Restore"/>
    /// <exception cref="WorldFaultedException">A tick of the world failed.</exception>
    public void Restore(ReadOnlySpan<uint> reuseCounters, ReadOnlySpan<int> freeSlots)
    {
        _world.ThrowIfFaulted(RestoreCall);
        _store.Ids.Restore(reuseCounters, freeSlots);
        _store.MarkWritten();
    }

    /// <inheritdoc cref="EntityIdAllocator.ReasonItIsNotAState"/>
    public string? ReasonItIsNotAState(ReadOnlySpan<uint> reuseCounters, ReadOnlySpan<int> freeSlots) =>
        _store.Ids.ReasonItIsNotAState(reuseCounters, freeSlots);
}
