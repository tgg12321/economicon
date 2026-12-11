// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// What a world holds itself to: the invariants its modules registered and how often it checks them, read
/// off the world itself. The check runs in <see cref="Advance"/>.
/// </summary>
public sealed partial class World
{
    /// <summary>
    /// How many ticks apart the world checks its invariants: every tick at 1, every seventh at 7, and never
    /// at 0. What its host built it with (<see cref="WorldBuilder.CheckInterval"/>), or, where the host
    /// asked for no interval, every tick in a run that checks store access and never in one that does not.
    /// </summary>
    public int CheckInterval { get; }

    /// <summary>How many invariants the world checks: every one any of its modules registered.</summary>
    public int InvariantCount => _invariants.Count;

    /// <summary>
    /// How many times the world has checked its invariants, the check that found a broken rule included.
    /// Read off the world rather than worked out again from <see cref="CheckInterval"/> and
    /// <see cref="Tick"/>, so a run report states how often a world's rules were checked instead of a
    /// reader redoing the tick's own arithmetic. Zero while checks are off.
    /// </summary>
    public long ChecksRun { get; private set; }

    /// <summary>
    /// The invariant the world checks <paramref name="order"/>th, with the module that registered it, so
    /// what a world holds itself to can be read off the world rather than found in a failure.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="InvariantCount"/>.
    /// </exception>
    public RegisteredInvariant GetInvariant(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, _invariants.Count);
        return new RegisteredInvariant(_invariants.IdAt(order), _invariants.ModuleAt(order));
    }
}
