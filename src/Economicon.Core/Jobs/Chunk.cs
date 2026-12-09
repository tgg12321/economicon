// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core.Jobs;

/// <summary>
/// One piece of a parallel loop, handed to <see cref="ChunkJob.RunChunk"/>: the elements from
/// <see cref="Start"/> up to but not including <see cref="End"/>. Which elements a chunk holds depends only
/// on the element count and the chunk size of the call, never on how many threads the scheduler has.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct Chunk
{
    internal Chunk(int index, int start, int end, int threadNumber)
    {
        Index = index;
        Start = start;
        End = end;
        ThreadNumber = threadNumber;
    }

    /// <summary>
    /// The chunk's place in the loop, from 0. It is the key of the chunk's own random stream
    /// (<see cref="RandomSource.ForChunk"/>) and the order partial results are combined in.
    /// </summary>
    public int Index { get; }

    public int Start { get; }

    public int End { get; }

    /// <summary>
    /// Which of the scheduler's threads is running the chunk: 0 for the thread that made the call, 1 and up
    /// for the workers. It may index storage a job keeps per thread; it must never reach a result, because
    /// which thread runs which chunk differs from run to run.
    /// </summary>
    public int ThreadNumber { get; }
}
