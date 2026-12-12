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

    /// <summary>The most IDs this world may hold alive at once, the bound it was made with.</summary>
    public int MaximumLiveIds => _maximumLiveIds;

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

    /// <summary>
    /// Takes back the state <see cref="ReuseCounters"/> and <see cref="CopyFreeSlots"/> read, replacing
    /// whatever this allocator held: from here on it hands out the IDs the allocator that state came from
    /// would have handed out next. A world loaded from a snapshot restores its allocator this way.
    /// </summary>
    /// <param name="reuseCounters">Every slot ever handed out, by slot, as <see cref="ReuseCounters"/> gives them.</param>
    /// <param name="freeSlots">The free slots, the one to be handed out first, as <see cref="CopyFreeSlots"/> copies them.</param>
    /// <exception cref="ArgumentException">
    /// The two are not a state an allocator of this world could be in: see
    /// <see cref="ReasonItIsNotAState"/>.
    /// </exception>
    public void Restore(ReadOnlySpan<uint> reuseCounters, ReadOnlySpan<int> freeSlots)
    {
        var reason = ReasonItIsNotAState(reuseCounters, freeSlots);
        if (reason is not null)
        {
            throw new ArgumentException(reason, nameof(reuseCounters));
        }

        if (_reuses.Length < reuseCounters.Length)
        {
            Array.Resize(ref _reuses, reuseCounters.Length);
            Array.Resize(ref _nextFreeSlot, reuseCounters.Length);
        }

        // The counters this allocator held past the state's slots are cleared: a slot the state never handed
        // out is one the next allocation hands out for the first time, and a counter left behind would make
        // its first ID carry the old one.
        if (_slotCount > reuseCounters.Length)
        {
            Array.Clear(_reuses, reuseCounters.Length, _slotCount - reuseCounters.Length);
        }

        reuseCounters.CopyTo(_reuses);
        _slotCount = reuseCounters.Length;
        LiveCount = reuseCounters.Length - freeSlots.Length;

        // The chain built from its end, so each slot points at the one freed before it and the first in the
        // span is the one the next allocation takes.
        _freeSlot = NoSlot;
        for (var i = freeSlots.Length - 1; i >= 0; i--)
        {
            _nextFreeSlot[freeSlots[i]] = _freeSlot;
            _freeSlot = freeSlots[i];
        }
    }

    /// <summary>
    /// Why <paramref name="reuseCounters"/> and <paramref name="freeSlots"/> are not a state an allocator of
    /// this world could be in, or null when they are: whoever reads a state out of bytes someone else wrote
    /// asks this and words the refusal in its own terms.
    /// </summary>
    public string? ReasonItIsNotAState(ReadOnlySpan<uint> reuseCounters, ReadOnlySpan<int> freeSlots)
    {
        if (reuseCounters.Length > _maximumLiveIds)
        {
            return FormattableString.Invariant(
                $"An entity ID allocator state of {reuseCounters.Length} slots is not one of this world's: it holds at most {_maximumLiveIds} live IDs at once, and every slot was handed out.");
        }

        var free = 0;
        for (var slot = 0; slot < reuseCounters.Length; slot++)
        {
            var counter = reuseCounters[slot];
            if (counter is 0 or uint.MaxValue)
            {
                return FormattableString.Invariant(
                    $"An entity ID allocator state says slot {slot} has a reuse counter of {counter}: a slot that was handed out has a counter of 1 to {uint.MaxValue - 1}, odd while it is alive.");
            }

            free += (int)(1 - (counter & 1));
        }

        // Each listed slot before their number, so a slot that is alive or listed twice is named rather than
        // counted: the number is what is left over once each of them is a free slot of its own.
        var reason = ReasonTheFreeSlotsAreNotTheEvenOnes(reuseCounters, freeSlots);
        if (reason is not null)
        {
            return reason;
        }

        return free == freeSlots.Length
            ? null
            : FormattableString.Invariant(
                $"An entity ID allocator state lists {freeSlots.Length} free {(freeSlots.Length == 1 ? "slot" : "slots")}, and its counters say {free} of its {reuseCounters.Length} slots are free: the free slots are every slot whose counter is even, in the order the next allocations take them.");
    }

    // Walked with a mark per slot, so a slot named twice is told apart from one named once: that costs a
    // span of the world's slots, which a restore (a load, never a tick) can pay.
    private static string? ReasonTheFreeSlotsAreNotTheEvenOnes(
        ReadOnlySpan<uint> reuseCounters, ReadOnlySpan<int> freeSlots)
    {
        var listed = new bool[reuseCounters.Length];
        foreach (var slot in freeSlots)
        {
            if ((uint)slot >= (uint)reuseCounters.Length)
            {
                return FormattableString.Invariant(
                    $"An entity ID allocator state lists free slot {slot}, which is not one of the {reuseCounters.Length} slots it gave a reuse counter for.");
            }

            if ((reuseCounters[slot] & 1) == 1)
            {
                return FormattableString.Invariant(
                    $"An entity ID allocator state lists free slot {slot}, whose reuse counter of {reuseCounters[slot]} is odd and says it is alive.");
            }

            if (listed[slot])
            {
                return FormattableString.Invariant(
                    $"An entity ID allocator state lists free slot {slot} twice, and a slot is free once.");
            }

            listed[slot] = true;
        }

        return null;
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
