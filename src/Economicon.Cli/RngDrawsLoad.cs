// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The <c>rng-draws</c> scenario: a tick that derives a fresh random stream for each of 1,000,000 entities -
/// one system, one tick, the entity's own ID - takes one 64-bit draw from each and folds them into a sum. It
/// is the shape core-load code has (design section 4.5): a system walking its entities draws from a stream it
/// derives for each one and keeps no generator between them. It reaches the streams and the IDs only through
/// Economicon.Core's public API, as a mod does. Public so the tests and the suite can run it, as
/// <see cref="DiagLoad"/> is.
/// </summary>
public sealed class RngDrawsLoad
{
    /// <summary>
    /// The entities one tick draws for, one draw each (work/m1-rng-ids/goal.md, <c>Performance</c>).
    /// </summary>
    public const int EntitiesPerTick = 1_000_000;

    // The system whose draws these are: the scenario's own name, so the key the streams are folded from is
    // one a reader of the report can look up.
    private static readonly NamespacedId DrawingSystem = new("engine:rng-draws");

    // A world's seed is handed in by whoever builds the world; the scenario has no world, so it fixes one.
    // Which value it is changes nothing it measures - a draw costs the same from any seed - and fixing it is
    // what makes a pass's sum a number every machine must reach.
    private static readonly WorldSeed Seed = new(1);

    // The IDs of the world the tick draws for, as a slot-indexed store holds them: the ones an allocator
    // hands out for a world of this size, made once here because filling them is setup and not a tick.
    private readonly EntityId[] _entities;

    /// <summary>The scenario's own tick: <see cref="EntitiesPerTick"/> entities, one draw each.</summary>
    public RngDrawsLoad()
        : this(EntitiesPerTick)
    {
    }

    /// <summary>
    /// A tick that draws for <paramref name="entities"/> entities, for a caller that wants the loop without
    /// the scenario's size: each entity's stream is derived the same way at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A tick of no draws measures nothing.</exception>
    public RngDrawsLoad(int entities)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(entities);

        var allocator = new EntityIdAllocator(entities);
        _entities = new EntityId[entities];
        for (var entity = 0; entity < _entities.Length; entity++)
        {
            _entities[entity] = allocator.Allocate();
        }
    }

    /// <summary>
    /// The sum of every draw the ticks so far folded; zero until the first tick. Read after a pass to prove
    /// the pass ran: nothing in the loop can be dropped while its sum leaves the method.
    /// </summary>
    public ulong Accumulated { get; private set; }

    /// <summary>
    /// Draws once from every entity's stream for tick <paramref name="tick"/> and folds the draws onto
    /// <see cref="Accumulated"/>.
    /// </summary>
    public void RunTick(long tick)
    {
        // The property is read and written once a tick, and the array once: a million draws fold in locals,
        // so the loop measures deriving a stream and drawing from it and not a property or a field.
        var accumulated = Accumulated;
        var entities = _entities;
        for (var entity = 0; entity < entities.Length; entity++)
        {
            // The tick number is the streams' own, so no two ticks of a pass draw the same numbers and a tick
            // that was skipped shows in the sum. Summing wraps on purpose: the sum is a fold of random bits
            // rather than a quantity in a game, so modulo 2^64 is the arithmetic and not an overflow.
            unchecked
            {
                accumulated += RandomSource
                    .ForEntity(Seed, DrawingSystem, entities[entity], tick)
                    .NextBits();
            }
        }

        Accumulated = accumulated;
    }
}
