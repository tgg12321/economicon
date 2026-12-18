// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Sim;

/// <summary>
/// What a system is told about the tick it is running in, and what it splits that tick's work across threads
/// with. Passed <c>in</c>, so running a system costs no allocation, and a plain value, so a system's job may
/// keep a copy for its chunks. Its spawns, removals and log scopes belong to the system's own thread: a chunk
/// draws from its stream and logs through its job's logger. A system reaches everything else through what its
/// module handed it when it was created.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct SystemContext
{
    private readonly EntityCommands _commands;
    private readonly JsonLinesLog _log;

    internal SystemContext(
        long tick, WorldSeed seed, NamespacedId system, int order, JobScheduler jobs, int chunkSize,
        EntityCommands commands, JsonLinesLog log, SystemStoreAccess access, DefDatabase defs)
    {
        _commands = commands;
        _log = log;
        Access = access;
        Defs = defs;
        Tick = tick;
        Seed = seed;
        System = system;
        Order = order;
        Jobs = jobs;
        ChunkSize = chunkSize;
    }

    /// <summary>Where the system being run comes in the tick's run order, which its commands are sorted by.</summary>
    internal int Order { get; }

    /// <summary>
    /// The store check of the world the system belongs to, which an action the system runs is held to. None
    /// in a context no world gave out.
    /// </summary>
    internal SystemStoreAccess? Access { get; }

    /// <summary>
    /// The defs the world is running on this tick: what a system reads its content from. A reload applies at
    /// the start of a tick (<see cref="ContentReloads.CommandType"/>), so every system of one tick reads one
    /// database, and the next tick's may be another one. A system that keeps content across ticks keeps the
    /// IDs, never the def objects.
    /// </summary>
    public DefDatabase Defs { get; }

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
    /// The job scheduler the world's host handed the world: what a system splits its work across threads
    /// with. Many worlds may share it.
    /// </summary>
    public JobScheduler Jobs { get; }

    /// <summary>
    /// How many elements the world's host said a chunk of parallel work holds. Where the chunks fall, and so
    /// what each chunk's stream draws for, follows from it and never from the number of threads.
    /// </summary>
    public int ChunkSize { get; }

    /// <summary>
    /// The random stream of one chunk of this system's work in this tick: the same draws whichever thread
    /// runs the chunk, and no other system's or chunk's.
    /// </summary>
    public RandomSource ChunkStream(in Chunk chunk) => RandomSource.ForChunk(Seed, System, chunk.Index, Tick);

    /// <summary>
    /// The scope in which the lines this system writes carry <paramref name="entity"/>:
    /// <c>using var _ = context.LogAbout(cart);</c>. Outside one, a line carries no entity, and the world
    /// takes the entity back off the log before the next system runs, so no line is about the wrong thing.
    /// On the system's own thread: the scope is the world log's, which a chunk on another thread does not own.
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
    /// or in <see cref="SystemPhase.Publish"/>. Or the call was made from inside a chunk of a parallel call,
    /// whose commands would come in whichever order the threads ran.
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
    /// or in <see cref="SystemPhase.Publish"/>. Or the call was made from inside a chunk of a parallel call,
    /// whose commands would come in whichever order the threads ran.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks store access, and the system did not declare every component
    /// <paramref name="entity"/> has among the stores it writes.
    /// </exception>
    public void Remove(EntityId entity) => _commands.Remove(in this, entity);
}
