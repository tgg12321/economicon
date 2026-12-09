// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The <c>entity-ids</c> scenario: a tick that removes 1,000 of a world's entities and allocates 1,000 fresh
/// ones in an allocator holding 100,000 live IDs, folding the new IDs into a sum. It is the shape a tick
/// applying a command buffer has - every removal first, then every allocation - which is the shape in which
/// the allocator's reuse order can be seen at all, and the slower of the two T10's spike measured
/// (work/m1-rng-ids/progress.md, T10). It reaches the IDs and the allocator only through Economicon.Core's
/// public API, as a mod does. Public so the tests and the suite can run it, as <see cref="DiagLoad"/> is.
/// </summary>
public sealed class EntityIdsLoad
{
    /// <summary>
    /// The entities the world holds while the tick churns it (work/m1-rng-ids/goal.md, <c>Performance</c>).
    /// </summary>
    public const int LiveIds = 100_000;

    /// <summary>
    /// How many of them one tick removes, and how many fresh ones it allocates in their place
    /// (work/m1-rng-ids/goal.md, <c>Performance</c>).
    /// </summary>
    public const int ChurnPerTick = 1_000;

    // How far apart the places one tick churns lie. Coprime with LiveIds (100,000 is 2^5 * 5^5, and 7,919 is
    // an odd prime that is not 5), so 1,000 steps from anywhere land on 1,000 different places and 100 ticks
    // replace every ID the world holds exactly once. Scattered rather than consecutive because that is the
    // shape T10 measured and what a world whose entities die here and there really does to the free list.
    private const int ChurnStride = 7_919;

    private readonly EntityIdAllocator _allocator = new(LiveIds);

    // The world's live IDs, as a slot-indexed store holds them: one place each, refilled in place when the
    // entity that was there is removed.
    private readonly EntityId[] _live = new EntityId[LiveIds];

    // Where the next tick starts churning. It walks on by the stride without resetting, so no tick churns
    // the places the tick before it did.
    private int _churnedFrom;

    /// <summary>A world filled to <see cref="LiveIds"/> entities, ready for its first tick.</summary>
    public EntityIdsLoad()
    {
        for (var place = 0; place < _live.Length; place++)
        {
            _live[place] = _allocator.Allocate();
        }
    }

    /// <summary>
    /// The sum of every ID the ticks so far allocated, its slot and its reuse counter as the 64 bits they
    /// are; zero until the first tick. Read after a pass to prove the pass ran: a reuse counter climbs with
    /// every churn of its slot, so a tick that was skipped, run twice or run out of turn reaches another sum.
    /// </summary>
    public ulong Accumulated { get; private set; }

    /// <summary>
    /// How many IDs the world holds now: <see cref="LiveIds"/> after the start and at the end of every tick,
    /// so a tick costs what the next one does.
    /// </summary>
    public int LiveCount => _allocator.LiveCount;

    /// <summary>The IDs the world holds now, one per place, in the order the tick walks them.</summary>
    public ReadOnlySpan<EntityId> Live => _live;

    /// <summary>
    /// Removes <see cref="ChurnPerTick"/> of the world's entities and allocates that many fresh ones in
    /// their places, folding the new IDs onto <see cref="Accumulated"/>. It takes no tick number, unlike the
    /// suite's other loads: the places a tick churns and the counters it hands out come from the allocator's
    /// own state, which has moved on by the end of every tick, so there is nothing a tick number would add
    /// to what makes one tick differ from the next.
    /// </summary>
    public void RunTick()
    {
        // The properties are read and written once a tick and the fields once: two thousand calls work on
        // locals, so the loop measures allocating and removing and not a property or a field.
        var accumulated = Accumulated;
        var live = _live;
        var allocator = _allocator;
        var churnedFrom = _churnedFrom;

        // Every removal first: that leaves ChurnPerTick slots free at once, which is the only shape in which
        // one reuse order differs from another (progress.md, T10).
        var place = churnedFrom;
        for (var churned = 0; churned < ChurnPerTick; churned++)
        {
            allocator.Remove(live[place]);
            place = NextPlace(place);
        }

        // Then the allocations, filling the same places back. Summing wraps on purpose: the sum is a fold of
        // IDs rather than a quantity in a game, so modulo 2^64 is the arithmetic and not an overflow.
        place = churnedFrom;
        for (var churned = 0; churned < ChurnPerTick; churned++)
        {
            var allocated = allocator.Allocate();
            live[place] = allocated;
            unchecked
            {
                accumulated += (uint)allocated.Slot | ((ulong)allocated.Reuse << 32);
            }

            place = NextPlace(place);
        }

        _churnedFrom = place;
        Accumulated = accumulated;
    }

    // The stride is below LiveIds, so one subtraction is the whole wrap and the loop needs no division.
    private static int NextPlace(int place)
    {
        var next = place + ChurnStride;
        return next >= LiveIds ? next - LiveIds : next;
    }
}
