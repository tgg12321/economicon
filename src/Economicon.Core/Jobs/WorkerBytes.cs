// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Core.Jobs;

/// <summary>
/// The bytes a <see cref="JobScheduler"/>'s worker threads have allocated, for a measurement that holds a
/// tick to allocating nothing (docs/design, section 9). Only a thread itself can read its own count
/// (<see cref="GC.GetAllocatedBytesForCurrentThread"/>), so a reading runs as one chunk on every thread of
/// the pool: each thread reads its count there and waits for the others, so none runs a second chunk and
/// none is left out.
/// </summary>
/// <remarks>
/// <para>
/// The calling thread's own count is left out: whoever measures the work reads that one itself. Read once
/// before the work and once after it, and the difference is what the work allocated on the workers. A
/// thread's count only ever rises, so no reading can be too low.
/// </para>
/// <para>
/// Nothing but the pool's own threads is on the count, which is what makes it exact: a count of the whole
/// process would also hold whatever a host, a game's other threads or the runtime allocated beside the
/// work. Read between calls, when no chunk of the work is running, and from one thread at a time: a reading
/// needs every thread of the pool, so two readings of one pool at once would each wait for the threads the
/// other holds.
/// </para>
/// </remarks>
public sealed class WorkerBytes
{
    private readonly JobScheduler _jobs;
    private readonly int _threadCount;
    private readonly Reading _reading;

    /// <summary>
    /// Reads the worker threads of <paramref name="jobs"/>, which was made for
    /// <paramref name="threadCount"/> threads in all.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="jobs"/> is none.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="threadCount"/> is below one.</exception>
    public WorkerBytes(JobScheduler jobs, int threadCount)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentOutOfRangeException.ThrowIfLessThan(threadCount, 1);
        _jobs = jobs;
        _threadCount = threadCount;
        _reading = new Reading(threadCount);
    }

    /// <summary>
    /// The bytes every worker thread of the pool has allocated since its own thread began, summed. The
    /// reading allocates nothing, on any thread.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Some thread of the pool ran no chunk of the reading, so the count would leave that thread out, or the
    /// pool has more threads than the reading was made for.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The pool has been disposed.</exception>
    public long Read()
    {
        _reading.Begin();
        _jobs.Run(_reading, _threadCount, chunkSize: 1);
        return _reading.Bytes();
    }

    /// <summary>
    /// One chunk for each thread of the pool. A chunk writes the count of the thread that runs it into the
    /// chunk's own slot, which is the chunk's and not the thread's so that a reading made for fewer threads
    /// than the pool has cannot write past the slots; that reading is refused below.
    /// </summary>
    // Internal for the refusal of a thread beyond the slots, which is the one behaviour no test can reach
    // through Read: which thread runs which chunk is left to chance.
    internal sealed class Reading(int threadCount) : ChunkJob
    {
        // A cache line of longs for each chunk: the threads write their slots at the same moment, and
        // neighbouring longs would make them wait on each other for the line (JobsLoad does the same).
        private const int SlotsPerChunk = 8;

        // Far more looks than a thread needs to wake on the busiest machine, and only ever used up by a
        // pool that cannot run a chunk on every thread: a reading that answers never spends them. Counted
        // in looks and not in time, because a simulation assembly reads no clock (the determinism rule).
        // A reading of 8 threads took 0.06 ms and of 32 threads 0.33 ms with the workers asleep on this PC
        // (work/m1-acceptance/progress.md, T4), while these looks are seconds of waiting: the margin is for
        // a hosted runner of two cores, which runs the same tests on a pool of eight.
        private const int LooksForTheOtherThreads = 3_000_000;

        private readonly long[] _bytes = new long[threadCount * SlotsPerChunk];

        // One flag for each thread number, written only by that thread: a thread that has arrived runs any
        // further chunk of the reading without waiting again.
        private readonly bool[] _arrived = new bool[threadCount];

        private int _arrivals;

        /// <summary>Lets the threads meet again, on the next reading.</summary>
        public void Begin()
        {
            Array.Clear(_bytes);
            Array.Clear(_arrived);
            _arrivals = 0;
        }

        /// <summary>What the threads of the last reading read, the calling thread's slot left at nothing.</summary>
        public long Bytes()
        {
            var bytes = 0L;
            for (var slot = 0; slot < _bytes.Length; slot += SlotsPerChunk)
            {
                bytes += _bytes[slot];
            }

            return bytes;
        }

        public override void RunChunk(in Chunk chunk)
        {
            if (chunk.ThreadNumber >= _arrived.Length)
            {
                throw new InvalidOperationException(Beyond(chunk.ThreadNumber, _arrived.Length));
            }

            // Read before the wait, so nothing the wait itself does could reach the count. The calling
            // thread's count is the caller's to read, so its slot stays at nothing.
            if (chunk.ThreadNumber != 0)
            {
                _bytes[chunk.Index * SlotsPerChunk] = GC.GetAllocatedBytesForCurrentThread();
            }

            WaitForTheOtherThreads(chunk.ThreadNumber);
        }

        // Waiting allocates nothing, so a reading can be taken inside an allocation measurement.
        private void WaitForTheOtherThreads(int threadNumber)
        {
            if (_arrived[threadNumber])
            {
                return;
            }

            _arrived[threadNumber] = true;
            Interlocked.Increment(ref _arrivals);
            for (var look = 0; look < LooksForTheOtherThreads; look++)
            {
                if (Volatile.Read(ref _arrivals) >= _arrived.Length)
                {
                    return;
                }

                Thread.Yield();
            }

            throw new InvalidOperationException(Missing(Volatile.Read(ref _arrivals), _arrived.Length));
        }

        // The numbers are turned into text before the message, which is then one plain string: tier L
        // simulation code formats nothing without naming a culture (the determinism rule).
        private static string Beyond(int threadNumber, int threads) =>
            $"A chunk ran on thread {Text(threadNumber)} of the pool, past the {Text(threads)} threads this "
            + "reading was made for: make the reading for as many threads as the pool has.";

        private static string Missing(int arrivals, int threads) =>
            $"Only {Text(arrivals)} of the {Text(threads)} threads ran a chunk of this reading, so what the "
            + "others allocated cannot be read: make the reading for as many threads as the pool has, and "
            + "read one pool from one thread at a time.";

        private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
    }
}
