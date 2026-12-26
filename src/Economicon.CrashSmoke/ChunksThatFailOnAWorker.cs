// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;

namespace Economicon.CrashSmoke;

/// <summary>
/// A parallel call whose failing chunk is always one a worker ran. Which thread takes which chunk is not
/// fixed, so the chunks the calling thread takes wait instead of throwing: the lowest-numbered chunk that
/// threw - the one the caller is given (<see cref="JobScheduler.Run"/>) - is then a worker's every time.
/// </summary>
internal sealed class ChunksThatFailOnAWorker : ChunkJob
{
    /// <summary>Chunks enough that a worker takes one, with none to spare for a thread doing nothing.</summary>
    public const int Chunks = 2;

    // Only bounds a run whose workers never start: a working scheduler wakes one before the caller's first
    // chunk, so the wait is over in microseconds.
    private static readonly TimeSpan WaitForAWorker = TimeSpan.FromSeconds(5);

    private int _aWorkerThrew;

    public override void RunChunk(in Chunk chunk)
    {
        if (chunk.ThreadNumber == 0)
        {
            SpinWait.SpinUntil(() => Volatile.Read(ref _aWorkerThrew) != 0, WaitForAWorker);
            return;
        }

        Volatile.Write(ref _aWorkerThrew, 1);
        throw new InvalidOperationException("The till would not open on a job worker.");
    }
}
