// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Sim;

/// <summary>
/// What a system is told about the tick it is running in, and what it splits that tick's work across threads
/// with. Passed <c>in</c>, so running a system costs no allocation, and a plain value, so a system's job may
/// keep a copy for its chunks; a system reaches everything else through what its module handed it when it
/// was created.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct SystemContext
{
    internal SystemContext(long tick, WorldSeed seed, NamespacedId system, JobScheduler jobs, int chunkSize)
    {
        Tick = tick;
        Seed = seed;
        System = system;
        Jobs = jobs;
        ChunkSize = chunkSize;
    }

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
}
