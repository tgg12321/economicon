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
internal sealed class ChunkedZoneModule : IModule
{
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
            new NamespacedId(SystemId), SystemPhase.Update, new ChunkedSystem(builder.Profiler)));
    }

    private sealed class ChunkedSystem(Profiler profiler) : ISystem
    {
        private readonly ChunkZones _chunks = new(profiler);

        public void Run(in SystemContext context) => context.Jobs.Run(_chunks, Chunks, chunkSize: 1);
    }

    private sealed class ChunkZones(Profiler profiler) : ChunkJob
    {
        public override void RunChunk(in Chunk chunk) => profiler.OpenZone(ZoneName, chunk).Dispose();
    }
}
