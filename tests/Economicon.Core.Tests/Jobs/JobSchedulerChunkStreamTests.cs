// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

public class JobSchedulerChunkStreamTests
{
    private const int Count = 10_000;
    private const int ChunkSize = 64;
    private const int ChunkCount = 157;
    private const long Tick = 1_234;

    private static readonly WorldSeed Seed = new(20_261_209);
    private static readonly NamespacedId System = new("engine:chunk-streams");

    // No generator is shared between threads: a chunk draws from the stream keyed by its own index, and the
    // index it is handed is its place in the loop whichever thread runs it. So the draw each element gets is
    // the one made by cutting the elements into chunks by hand and calling RandomSource.ForChunk for chunk
    // 0, 1, 2 and so on, with any number of threads.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    [TestCase(32, Category = "Slow")] // In the slow tier: under a second on free cores, 1 to 5 s when other work holds them (progress.md, T5).
    public void Run_EachChunkDrawingFromItsOwnStream_GivesEveryElementTheDrawForChunkMakesForIt(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var job = new DrawingJob();

        scheduler.Run(job, Count, ChunkSize);

        Assert.That(job.Draws, Is.EqualTo(DrawsOfEveryElementChunkByChunk()));
    }

    private static ulong[] DrawsOfEveryElementChunkByChunk()
    {
        var draws = new ulong[Count];
        for (var chunk = 0; chunk < ChunkCount; chunk++)
        {
            var source = RandomSource.ForChunk(Seed, System, chunk, Tick);
            for (var element = chunk * ChunkSize; element < Count && element < (chunk + 1) * ChunkSize; element++)
            {
                draws[element] = source.NextBits();
            }
        }

        return draws;
    }

    private sealed class DrawingJob : ChunkJob
    {
        public ulong[] Draws { get; } = new ulong[Count];

        public override void RunChunk(in Chunk chunk)
        {
            var source = RandomSource.ForChunk(Seed, System, chunk.Index, Tick);
            for (var element = chunk.Start; element < chunk.End; element++)
            {
                Draws[element] = source.NextBits();
            }
        }
    }
}
