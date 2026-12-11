// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module whose one system splits its work into chunks and opens a zone inside each, so a test
/// can see what a captured tick holds for a world that uses the run's threads. A zone inside a chunk is
/// recorded under the number of the thread that ran it, which the profiler must have a ring for: a run with
/// more threads than the machine's default is what proves it does.
/// </summary>
/// <param name="chunksPerThread">
/// Counted one per chunk under the number of the thread that ran it, so a test can hold the zones a hitch
/// reports against the chunks that were really run there. Each thread writes its own slot alone, and the
/// test reads them once the run is over. Empty where a test does not count them.
/// </param>
internal sealed class ChunkedZoneModule(long[] chunksPerThread) : IModule
{
    public ChunkedZoneModule()
        : this([])
    {
    }

    public const string Named = "chunkmod:mod";

    public const string SystemId = "chunkmod:chunked";

    /// <summary>The zone each chunk opens.</summary>
    public const string ZoneName = "chunkmod:chunk";

    /// <summary>How many chunks of one element a tick runs: enough that every thread of a run gets some.</summary>
    public const int Chunks = 256;

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddSystem(new SystemDeclaration(
            new NamespacedId(SystemId), SystemPhase.Update,
            new ChunkedSystem(builder.Profiler, chunksPerThread)));
    }

    private sealed class ChunkedSystem(Profiler profiler, long[] chunksPerThread) : ISystem
    {
        private readonly ChunkZones _chunks = new(profiler, chunksPerThread);

        public void Run(in SystemContext context) => context.Jobs.Run(_chunks, Chunks, chunkSize: 1);
    }

    private sealed class ChunkZones(Profiler profiler, long[] chunksPerThread) : ChunkJob
    {
        public override void RunChunk(in Chunk chunk)
        {
            profiler.OpenZone(ZoneName, chunk).Dispose();
            if (chunk.ThreadNumber < chunksPerThread.Length)
            {
                chunksPerThread[chunk.ThreadNumber]++;
            }
        }
    }
}
