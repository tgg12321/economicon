// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

public class JobSchedulerReductionTests
{
    private const int Count = 10_000;
    private const int ChunkSize = 64;
    private const int ChunkCount = 157;
    private const long Tick = 77;
    private const long Initial = 12_345;

    private static readonly WorldSeed Seed = new(20_261_209);
    private static readonly NamespacedId System = new("engine:reduction");

    // The partials are combined first chunk to last whichever thread finished which chunk first, so a combine
    // whose result depends on the order gives the bits one thread gets folding the same chunks by hand. With
    // more than one thread the first chunk is made to finish after a later one, so a fold in the order the
    // chunks finished would give other bits.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    [TestCase(32, Category = "Slow")] // In the slow tier: under a second on free cores, 1 to 5 s when other work holds them (progress.md, T5).
    public void Reduce_WithACombineThatDependsOnTheOrder_GivesTheFoldOfTheChunksFirstToLast(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var reduction = new OrderSensitiveReduction(threadCount);

        var result = scheduler.Reduce(reduction, Count, ChunkSize, Initial);

        Assert.That(result, Is.EqualTo(FoldOfTheChunksFirstToLast()));
    }

    [TestCase(1)]
    [TestCase(8)]
    public void Reduce_CombinesOnTheCallingThreadOnceForEachChunkInChunkOrder(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var reduction = new CombineRecordingReduction();

        scheduler.Reduce(reduction, Count, ChunkSize, initial: -1);

        Assert.Multiple(() =>
        {
            Assert.That(reduction.CombinedChunks, Is.EqualTo(Enumerable.Range(0, ChunkCount)));
            Assert.That(reduction.CombiningThreads, Is.All.SameAs(Thread.CurrentThread));
        });
    }

    [Test]
    public void Reduce_OverNoElements_ReturnsTheInitialValue()
    {
        using var scheduler = new JobScheduler(threadCount: 2);
        var reduction = new CombineRecordingReduction();

        var result = scheduler.Reduce(reduction, count: 0, ChunkSize, initial: 99);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(99));
            Assert.That(reduction.CombinedChunks, Is.Empty);
        });
    }

    // A sum too large for its type must fail and never wrap (design section 5). The combine is the caller's
    // own code run on the caller's thread, so what DMath throws there is what the caller of Reduce catches.
    [TestCase(1)]
    [TestCase(8)]
    public void Reduce_WhenTheCombineOverflows_ThrowsTheOverflowDMathThrows(int threadCount)
    {
        using var scheduler = new JobScheduler(threadCount);
        var reduction = new SummingReduction(partial: long.MaxValue / 2);

        Assert.That(
            () => scheduler.Reduce(reduction, count: 3 * ChunkSize, ChunkSize, initial: 0L),
            Throws.TypeOf<OverflowException>());
    }

    [Test]
    public void Reduce_AfterACombineThatThrew_RunsTheSameReductionAgain()
    {
        using var scheduler = new JobScheduler(threadCount: 2);
        var reduction = new SummingReduction(partial: long.MaxValue / 2);
        Assert.That(() => scheduler.Reduce(reduction, count: 3 * ChunkSize, ChunkSize, initial: 0L), Throws.Exception);

        var result = scheduler.Reduce(reduction, count: 2 * ChunkSize, ChunkSize, initial: 1L);

        Assert.That(result, Is.EqualTo(long.MaxValue));
    }

    // A reduction keeps its partials between a call's chunks and its fold, so two calls at once on one
    // object would fold each other's partials. Refused in words, like a call from inside a chunk.
    [Test]
    public void Reduce_WithAReductionThatIsAlreadyRunning_FailsAndSaysSo()
    {
        using var scheduler = new JobScheduler(threadCount: 2);
        using var another = new JobScheduler(threadCount: 1);
        var reduction = new SelfReducingReduction(another);

        Assert.That(
            () => scheduler.Reduce(reduction, Count, ChunkSize, initial: 0L),
            Throws.InvalidOperationException.With.Message.Contains("already running"));
    }

    private static long FoldOfTheChunksFirstToLast()
    {
        var combined = Initial;
        for (var chunk = 0; chunk < ChunkCount; chunk++)
        {
            var end = Math.Min(Count, (chunk + 1) * ChunkSize);
            combined = OrderSensitiveReduction.Fold(combined, OrderSensitiveReduction.PartialOf(chunk, chunk * ChunkSize, end));
        }

        return combined;
    }

    /// <summary>
    /// Each chunk's partial is the sum of one draw per element from the chunk's own stream; the combine is a
    /// polynomial step, which gives another value for any other order of the partials.
    /// </summary>
    private sealed class OrderSensitiveReduction(int threadCount) : ChunkReduction<long>
    {
        private const long Multiplier = 1_000_003;

        private readonly Rendezvous _rendezvous = new(threadCount);
        private int _laterChunksDone;

        // Wrapping on purpose: the fold is a test instrument that must tell every order apart, not a sum.
        public static long Fold(long combined, long partial) => unchecked((combined * Multiplier) + partial);

        public static long PartialOf(int chunk, int start, int end)
        {
            var source = RandomSource.ForChunk(Seed, System, chunk, Tick);
            var sum = 0L;
            for (var element = start; element < end; element++)
            {
                sum += source.NextLong(1, 1_000_000);
            }

            return sum;
        }

        protected override long ReduceChunk(in Chunk chunk)
        {
            _rendezvous.Arrive(chunk.ThreadNumber);
            var partial = PartialOf(chunk.Index, chunk.Start, chunk.End);
            if (chunk.Index > 0)
            {
                Interlocked.Increment(ref _laterChunksDone);
            }
            else if (threadCount > 1)
            {
                // The time only bounds a broken scheduler; a working one always has a later chunk to finish.
                SpinWait.SpinUntil(() => Volatile.Read(ref _laterChunksDone) > 0, millisecondsTimeout: 30_000);
            }

            return partial;
        }

        protected override long Combine(long combined, long partial) => Fold(combined, partial);
    }

    /// <summary>A chunk's partial is its index, so the combine can write down which chunk it was handed.</summary>
    private sealed class CombineRecordingReduction : ChunkReduction<int>
    {
        public List<int> CombinedChunks { get; } = [];

        public List<Thread> CombiningThreads { get; } = [];

        protected override int ReduceChunk(in Chunk chunk) => chunk.Index;

        protected override int Combine(int combined, int partial)
        {
            CombinedChunks.Add(partial);
            CombiningThreads.Add(Thread.CurrentThread);
            return partial;
        }
    }

    private sealed class SummingReduction(long partial) : ChunkReduction<long>
    {
        protected override long ReduceChunk(in Chunk chunk) => partial;

        protected override long Combine(long combined, long partial) => DMath.Add(combined, partial);
    }

    /// <summary>Its first chunk starts the same reduction again, on a scheduler of its own.</summary>
    private sealed class SelfReducingReduction(JobScheduler another) : ChunkReduction<long>
    {
        protected override long ReduceChunk(in Chunk chunk) =>
            chunk.Index == 0 ? another.Reduce(this, count: 8, chunkSize: 4, initial: 0L) : 1;

        protected override long Combine(long combined, long partial) => DMath.Add(combined, partial);
    }
}
