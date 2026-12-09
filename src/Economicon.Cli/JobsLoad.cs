// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Cli;

/// <summary>
/// The <c>jobs-load</c> scenario: a tick that makes one ordered reduction over 1,000,000 elements on a job
/// scheduler of the thread count it is handed. It is the work design section 4.5 says a system does: each
/// chunk draws from its own stream, one draw, one <see cref="Fixed64"/> multiply and a checked add per
/// element, and the chunks' partials are combined in chunk order by a combine that depends on the order. It
/// reaches the scheduler only through Economicon.Core's public API, as a mod does. Public so the tests and
/// the suite can run it, as <see cref="DiagLoad"/> is.
/// </summary>
public sealed class JobsLoad : IDisposable
{
    /// <summary>The elements one tick reduces (work/m1-jobs/goal.md, <c>Performance</c>).</summary>
    public const int ElementsPerTick = 1_000_000;

    // The chunk size the spike measured fastest for this body (work/m1-jobs/questions.md, A9). A system is
    // handed its chunk size; the scenario has no world to hand it one, so it fixes this.
    internal const int ScenarioChunkSize = 1_024;

    // The system whose draws these are: the scenario's own name, so the key the chunks' streams are folded
    // from is one a reader of the report can look up.
    private static readonly NamespacedId ReducingSystem = new("engine:jobs-load");

    // A world's seed is handed in by whoever builds the world; the scenario has no world, so it fixes one, as
    // rng-draws does (RngDrawsLoad).
    private static readonly WorldSeed Seed = new(1);

    // The amounts repeat every thousand elements, from 1 to 1,000: small enough that a tick's fold stays far
    // inside a long, and different enough that a chunk folded out of place is another number.
    private const int DistinctAmounts = 1_000;

    private readonly JobScheduler _scheduler;
    private readonly DrawnAmounts _reduction;
    private readonly int _elements;

    /// <summary>The scenario's own tick on <paramref name="threadCount"/> threads.</summary>
    public JobsLoad(int threadCount)
        : this(threadCount, ElementsPerTick, ScenarioChunkSize)
    {
    }

    /// <summary>
    /// A tick that reduces <paramref name="elements"/> elements in chunks of <paramref name="chunkSize"/>,
    /// for a caller that wants the tick without the scenario's size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A tick of no threads, elements or chunks.</exception>
    public JobsLoad(int threadCount, int elements, int chunkSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(elements);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkSize);

        _elements = elements;
        Work = WorkOn(threadCount, elements, chunkSize);
        _scheduler = new JobScheduler(threadCount);

        // Filled here because it is setup and not a tick.
        var amounts = new long[elements];
        for (var element = 0; element < amounts.Length; element++)
        {
            amounts[element] = (element % DistinctAmounts) + 1;
        }

        _reduction = new DrawnAmounts(amounts, threadCount);
    }

    /// <summary>The threads the tick's reduction runs on, its chunk size and the chunks it is cut into.</summary>
    public ParallelWork Work { get; }

    /// <summary>
    /// What <see cref="Work"/> is for the scenario's own tick on <paramref name="threadCount"/> threads, for
    /// whoever declares the scenario before a load is made.
    /// </summary>
    public static ParallelWork ScenarioWorkOn(int threadCount) =>
        WorkOn(threadCount, ElementsPerTick, ScenarioChunkSize);

    /// <summary>
    /// The sum of what every tick so far folded; zero until the first tick. It is the same number with any
    /// thread count, and read after a pass it says which ticks really ran.
    /// </summary>
    public ulong Accumulated { get; private set; }

    /// <summary>
    /// The bytes the scheduler's workers have allocated since each ran its first chunk of this load. The
    /// caller's own thread is left out: whoever measures the tick reads that count itself.
    /// </summary>
    public long AllocatedOnWorkers => _reduction.AllocatedOnWorkers;

    /// <summary>Reduces the tick's elements and adds what they fold into to <see cref="Accumulated"/>.</summary>
    /// <exception cref="OverflowException">
    /// A chunk's sum or the fold is outside the range a <see cref="long"/> holds. The amounts keep both far
    /// inside it, so this is the scenario breaking rather than a case it measures.
    /// </exception>
    public void RunTick(long tick)
    {
        // The tick number is the streams' own, so no two ticks of a pass draw the same numbers.
        _reduction.Tick = tick;
        var folded = _scheduler.Reduce(_reduction, _elements, Work.ChunkSize, initial: 0L);

        // Summing wraps on purpose: the sum is a fold of the ticks' results rather than a quantity in a game,
        // so modulo 2^64 is the arithmetic and not an overflow (RngDrawsLoad).
        Accumulated = unchecked(Accumulated + (ulong)folded);
    }

    public void Dispose() => _scheduler.Dispose();

    // The last chunk holds the remainder, so the chunks are the elements over the chunk size, rounded up.
    private static ParallelWork WorkOn(int threadCount, int elements, int chunkSize) =>
        new(threadCount, chunkSize, ((elements - 1) / chunkSize) + 1);

    /// <summary>
    /// The reduction, made once and reused every tick (work/m1-jobs/questions.md, A7 and A15). It also counts
    /// the bytes each of the scheduler's threads allocates, because nothing outside a thread can read its
    /// count: each thread reads its own at the start of the first chunk it runs and at the end of every
    /// chunk, which covers its chunks and what the scheduler does on that thread between them (A10).
    /// </summary>
    private sealed class DrawnAmounts : ChunkReduction<long>
    {
        private const long NotRead = -1;

        // A cache line of longs for each thread: a thread writes its count at the end of every chunk, and
        // eight threads writing neighbouring longs would wait on each other for the line. The first slot of a
        // thread's line holds its count at its first chunk and the second its count at its latest.
        private const int SlotsPerThread = 8;
        private const int AtLatestChunk = 1;

        private readonly long[] _amounts;
        private readonly long[] _bytes;

        public DrawnAmounts(long[] amounts, int threadCount)
        {
            _amounts = amounts;
            _bytes = new long[threadCount * SlotsPerThread];
            Array.Fill(_bytes, NotRead);
        }

        public long Tick { get; set; }

        // Thread 0 is the caller, so the workers start at 1. Read by the caller between two calls, when no
        // worker is inside a chunk.
        public long AllocatedOnWorkers
        {
            get
            {
                var bytes = 0L;
                for (var slot = SlotsPerThread; slot < _bytes.Length; slot += SlotsPerThread)
                {
                    bytes += _bytes[slot + AtLatestChunk] - _bytes[slot];
                }

                return bytes;
            }
        }

        protected override long ReduceChunk(in Chunk chunk)
        {
            var slot = chunk.ThreadNumber * SlotsPerThread;
            if (_bytes[slot] == NotRead)
            {
                _bytes[slot] = GC.GetAllocatedBytesForCurrentThread();
            }

            // The chunk's own stream: its index is the key, so the draws are the same whichever thread runs
            // the chunk and however many threads there are.
            var source = RandomSource.ForChunk(Seed, ReducingSystem, chunk.Index, Tick);
            var amounts = _amounts;
            var sum = 0L;
            for (var element = chunk.Start; element < chunk.End; element++)
            {
                sum = checked(sum + ((Fixed64)amounts[element] * source.NextFraction()).Raw);
            }

            _bytes[slot + AtLatestChunk] = GC.GetAllocatedBytesForCurrentThread();
            return sum;
        }

        // Neither associative nor commutative: halving what came before makes the result depend on the
        // order the partials are folded in, so a fold in any order but the chunks' own is another number.
        protected override long Combine(long combined, long chunkPartial) => DMath.Add(combined >> 1, chunkPartial);
    }
}
