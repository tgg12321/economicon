// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Tests.Jobs;

/// <summary>
/// The bytes each thread of a scheduler allocated while it ran chunks. <c>Allocation.Measure</c> reads the
/// calling thread only, so a closure or a boxed value made on a worker reads as nothing there. Here each
/// thread reads its own count at the start of the first chunk it runs and at the end of the last, which
/// covers its chunks and everything the scheduler did on that thread in between, and which no other thread
/// can move (work/m1-jobs/progress.md, T1).
/// </summary>
/// <remarks>
/// The count is exact under the same two conditions as <c>Allocation.Measure</c> (no background collection,
/// no fixture running beside this one); a test that uses both gets them checked by that call.
/// </remarks>
internal sealed class ThreadAllocations(int threadCount)
{
    private const long NotRead = -1;

    // One slot per thread number, written only by that thread.
    private readonly long[] _atFirstChunk = NotYetRead(threadCount);
    private readonly long[] _atLastChunk = NotYetRead(threadCount);

    /// <summary>How many of the scheduler's threads ran at least one chunk.</summary>
    public int ThreadsThatRanAChunk => _atFirstChunk.Count(bytes => bytes != NotRead);

    /// <summary>The bytes allocated on the workers, the calling thread (number 0) left out.</summary>
    public long BytesOnWorkers
    {
        get
        {
            var bytes = 0L;
            for (var worker = 1; worker < _atFirstChunk.Length; worker++)
            {
                bytes += _atLastChunk[worker] - _atFirstChunk[worker];
            }

            return bytes;
        }
    }

    public void ChunkStarts(int threadNumber)
    {
        if (_atFirstChunk[threadNumber] == NotRead)
        {
            _atFirstChunk[threadNumber] = GC.GetAllocatedBytesForCurrentThread();
            _atLastChunk[threadNumber] = _atFirstChunk[threadNumber];
        }
    }

    public void ChunkEnds(int threadNumber) => _atLastChunk[threadNumber] = GC.GetAllocatedBytesForCurrentThread();

    private static long[] NotYetRead(int threadCount)
    {
        var readings = new long[threadCount];
        Array.Fill(readings, NotRead);
        return readings;
    }
}
