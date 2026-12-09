// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a system is told about the tick it is running in. Passed <c>in</c>, so running a system costs no
/// allocation; a system reaches everything else through what its module handed it when it was created.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct SystemContext
{
    private readonly EntityCommands _commands;
    private readonly JsonLinesLog _log;

    internal SystemContext(
        long tick, WorldSeed seed, NamespacedId system, int order, EntityCommands commands, JsonLinesLog log)
    {
        _commands = commands;
        _log = log;
        Tick = tick;
        Seed = seed;
        System = system;
        Order = order;
    }

    /// <summary>Where the system being run comes in the tick's run order, which its commands are sorted by.</summary>
    internal int Order { get; }

    /// <summary>The number of the tick being run: 0 for a new world's first tick.</summary>
    public long Tick { get; }

    /// <summary>
    /// The world's random root. A draw a system takes is <c>RandomSource.ForEntity(ctx.Seed, ctx.System,
    /// entity, ctx.Tick)</c>, so the same world gives the same draws on every machine and no two systems of
    /// one tick share a stream.
    /// </summary>
    public WorldSeed Seed { get; }

    /// <summary>The ID of the system being run, so what it logs and draws is keyed by its own identity.</summary>
    public NamespacedId System { get; }

    /// <summary>
    /// The scope in which the lines this system writes carry <paramref name="entity"/>:
    /// <c>using var _ = context.LogAbout(cart);</c>. Outside one, a line carries no entity, and the world
    /// takes the entity back off the log before the next system runs, so no line is about the wrong thing.
    /// </summary>
    public LoggedEntity LogAbout(EntityId entity) => _log.ForEntity(entity);

    /// <summary>
    /// Records the spawn of an entity of <paramref name="archetype"/> in the world's command buffer. The
    /// system gives the entity's components their starting values through what it gets back. Nothing
    /// changes yet: the entity gets its <see cref="EntityId"/> and its row when the world applies the tick's
    /// structural changes (<see cref="SystemPhase.ApplyStructuralChanges"/>), so the systems of
    /// <see cref="SystemPhase.Publish"/> and of the next tick are the first to see it.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="archetype"/> was registered for another world.</exception>
    /// <exception cref="InvalidOperationException">
    /// The system runs after the world applied the tick's structural changes: in the engine's own phase
    /// or in <see cref="SystemPhase.Publish"/>.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks store access, and the system did not declare every component of
    /// <paramref name="archetype"/> among the stores it writes.
    /// </exception>
    public NewEntity Spawn(Archetype archetype) => _commands.Spawn(in this, archetype);

    /// <summary>
    /// Records the removal of <paramref name="entity"/> in the world's command buffer. Nothing changes yet:
    /// the entity keeps its row and its values until the world applies the tick's structural changes
    /// (<see cref="SystemPhase.ApplyStructuralChanges"/>). An entity removed more than once in a tick, by
    /// one system or by several, is removed once.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="entity"/> is not alive.</exception>
    /// <exception cref="InvalidOperationException">
    /// The system runs after the world applied the tick's structural changes: in the engine's own phase
    /// or in <see cref="SystemPhase.Publish"/>.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks store access, and the system did not declare every component
    /// <paramref name="entity"/> has among the stores it writes.
    /// </exception>
    public void Remove(EntityId entity) => _commands.Remove(in this, entity);
}
