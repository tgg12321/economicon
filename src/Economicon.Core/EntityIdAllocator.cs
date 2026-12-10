// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Economicon.Core;

/// <summary>
/// The entity IDs of one world (design section 4.1): it hands out an <see cref="EntityId"/>, takes one back
/// and says whether one is still alive. A world owns one of these and nothing is shared between worlds, so
/// two worlds given the same calls hand out the same IDs however many of them run in one process. A freed
/// slot is handed out again most-recently-freed first, with its reuse counter two further on
/// (work/m1-rng-ids/progress.md, T10).
/// </summary>
public sealed class EntityIdAllocator
{
    /// <summary>
    /// The most times one slot can be handed out. The reuse counter is a 32-bit field bumped on allocation
    /// and on removal alike, so one slot's allocations are half of what it holds.
    /// </summary>
    public const int AllocationsPerSlot = int.MaxValue;

    // The counter a freed slot that has been handed out AllocationsPerSlot times carries: the next allocation
    // would make a live counter that no removal could bump again.
    private const uint LastCounterOfASpentSlot = uint.MaxValue - 1;

    private const int NoSlot = -1;

    // Small enough that a world holding a handful of entities pays nothing for the bound it stated, and the
    // arrays double from here up to that bound.
    private const int FirstSlots = 16;

    private readonly int _maximumLiveIds;

    // The reuse counter of every slot that has ever been handed out: odd while the slot is live, even while
    // it is free. Liveness needs no second array and no live flag, which is what makes it one read and one
    // compare (0.26 ns measured, progress.md T10).
    private uint[] _reuses;

    // The free slots as a chain through the slots themselves: _freeSlot is the one most recently freed and
    // _nextFreeSlot[slot] the one freed before it. A free list in the slot array costs no further memory and
    // no allocation per tick.
    private int[] _nextFreeSlot;

    private int _slotCount;
    private int _freeSlot = NoSlot;

    /// <summary>
    /// The IDs of a world that holds at most <paramref name="maximumLiveIds"/> entities at once. A world says
    /// how large it may get so that the limit is a number the allocator can name and a test can reach
    /// (work/m1-rng-ids/questions.md, A9); its storage starts small and grows up to that bound.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="maximumLiveIds"/> is not at least one.
    /// </exception>
    public EntityIdAllocator(int maximumLiveIds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumLiveIds, 1);
        _maximumLiveIds = maximumLiveIds;
        var firstSlots = maximumLiveIds < FirstSlots ? maximumLiveIds : FirstSlots;
        _reuses = new uint[firstSlots];
        _nextFreeSlot = new int[firstSlots];
    }

    /// <summary>How many IDs are alive now.</summary>
    public int LiveCount { get; private set; }

    /// <summary>
    /// The next ID: the slot freed most recently, or a slot never used before when none is free.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Every ID the world may hold at once is alive, or the slot that would be reused has been handed out
    /// <see cref="AllocationsPerSlot"/> times.
    /// </exception>
    public EntityId Allocate()
    {
        var slot = _freeSlot;
        if (slot == NoSlot)
        {
            slot = SlotNeverUsed();
        }
        else
        {
            if (_reuses[slot] == LastCounterOfASpentSlot)
            {
                ThrowSlotIsSpent(slot);
            }

            _freeSlot = _nextFreeSlot[slot];
        }

        var reuse = _reuses[slot] + 1;
        _reuses[slot] = reuse;
        LiveCount++;
        return new EntityId(slot, reuse);
    }

    /// <summary>
    /// Takes <paramref name="id"/> back: its slot is free for the next allocation and the ID is dead for
    /// good.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="id"/> is not alive in this world.</exception>
    public void Remove(EntityId id)
    {
        if (!IsAlive(id))
        {
            throw new ArgumentException(
                $"Entity ID {id} is not alive, so it cannot be removed: it was removed already, it was never "
                + "allocated, or it belongs to another world.",
                nameof(id));
        }

        var slot = id.Slot;
        _reuses[slot] = id.Reuse + 1;
        _nextFreeSlot[slot] = _freeSlot;
        _freeSlot = slot;
        LiveCount--;
    }

    /// <summary>
    /// Whether <paramref name="id"/> is one of the IDs alive now. The default ID and every removed one are
    /// not: a reuse counter that is even belongs to no live entity.
    /// </summary>
    public bool IsAlive(EntityId id)
    {
        var slot = id.Slot;
        if ((uint)slot >= (uint)_slotCount)
        {
            return false;
        }

        var reuse = _reuses[slot];
        return reuse == id.Reuse && (reuse & 1) == 1;
    }

    /// <summary>
    /// The reuse counter of every slot handed out so far, by slot: odd while the slot is alive. With
    /// <see cref="CopyFreeSlots"/> it is the allocator's whole state, which a world hashes and saves.
    /// </summary>
    public ReadOnlySpan<uint> ReuseCounters => _reuses.AsSpan(0, _slotCount);

    /// <summary>
    /// Copies the free slots into <paramref name="destination"/>, the one the next allocation takes first,
    /// and says how many there are: the slots handed out so far less <see cref="LiveCount"/>.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="destination"/> has no room for them.</exception>
    public int CopyFreeSlots(Span<int> destination)
    {
        var free = _slotCount - LiveCount;
        if (destination.Length < free)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Entity ID allocator has {free} free slots, and the span to copy them into has room for {destination.Length}."),
                nameof(destination));
        }

        var slot = _freeSlot;
        for (var i = 0; i < free; i++)
        {
            destination[i] = slot;
            slot = _nextFreeSlot[slot];
        }

        return free;
    }

    private int SlotNeverUsed()
    {
        if (_slotCount == _maximumLiveIds)
        {
            throw new InvalidOperationException(
                FormattableString.Invariant(
                    $"Entity ID allocator holds at most {_maximumLiveIds} live IDs at once, the maximum this world was made with, and that many are alive."));
        }

        if (_slotCount == _reuses.Length)
        {
            GrowSlots();
        }

        return _slotCount++;
    }

    private void GrowSlots()
    {
        var doubled = (long)_reuses.Length * 2;
        var grown = (int)(doubled > _maximumLiveIds ? _maximumLiveIds : doubled);
        Array.Resize(ref _reuses, grown);
        Array.Resize(ref _nextFreeSlot, grown);
    }

    [DoesNotReturn]
    private static void ThrowSlotIsSpent(int slot) =>
        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"Entity ID allocator hands one slot out at most {AllocationsPerSlot} times, and slot {slot} has had that many; no further ID can be made from it."));
}
