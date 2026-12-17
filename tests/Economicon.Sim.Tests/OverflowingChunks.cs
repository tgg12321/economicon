// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Testing;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system that splits its tick's work across the threads of the scheduler its world handed it, and whose
/// chunks overflow on a worker thread and nowhere else: what a test points at the tick to see a worker's
/// overflow reported against the system that scheduled the work. Every thread of the scheduler takes a chunk
/// before any of them finishes, so a worker always runs one.
/// </summary>
internal sealed class OverflowingChunks(int threadCount, int chunksPerThread = 4) : ISystem
{
    private readonly OverflowingChunk _chunks = new(threadCount);
    private readonly int _chunkCount = threadCount * chunksPerThread;

    /// <summary>Whether a chunk on a worker thread, and not the tick's own thread, was what overflowed.</summary>
    internal bool OverflowedOnAWorker => _chunks.OverflowedOnAWorker;

    public void Run(in SystemContext context) =>
        context.Jobs.Run(_chunks, count: _chunkCount * context.ChunkSize, context.ChunkSize);

    private sealed class OverflowingChunk(int threadCount) : ChunkJob
    {
        private readonly Rendezvous _rendezvous = new(threadCount);

        // Held rather than written as a constant: the point is the overflow a chunk's arithmetic takes.
        private readonly long _atTheLimit = long.MaxValue;

        private bool _overflowedOnAWorker;

        internal bool OverflowedOnAWorker => Volatile.Read(ref _overflowedOnAWorker);

        public override void RunChunk(in Chunk chunk)
        {
            _rendezvous.Arrive(chunk.ThreadNumber);
            if (chunk.ThreadNumber == 0)
            {
                return;
            }

            Volatile.Write(ref _overflowedOnAWorker, true);
            _ = DMath.Add(_atTheLimit, 1);
        }
    }
}
