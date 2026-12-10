// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests.Jobs;

// Several worlds share one pool (design section 4.5): each world's tick is a caller on a thread of its own.
public class JobSchedulerSharedPoolTests
{
    private const int ThreadCount = 8;
    private const int Count = 1_000;
    private const int ChunkSize = 16;
    private const int ChunkCount = 63;
    private const int CallsEach = 50;

    // What a caller computes must not depend on who else is using the pool. Each caller runs a loop that
    // draws from its chunks' streams and a reduction whose combine depends on the order, under a seed of its
    // own, and compares every call with what the same work gave when it had the pool to itself. In their
    // first call the callers wait for each other inside a chunk, so the calls are known to overlap.
    [TestCase(2)]
    [TestCase(8, Category = "Slow")] // 15 threads: about 10 ms on free cores, 1.5 s on a build server of 4.
    public void CallersAtTheSameTime_EachGetExactlyTheResultTheyGetAlone(int callers)
    {
        using var scheduler = new JobScheduler(ThreadCount);
        var allInsideACall = new Rendezvous(callers);
        var work = Enumerable.Range(0, callers).Select(caller => new CallerWork(caller, allInsideACall)).ToArray();
        var alone = work.Select(mine => mine.RunOn(scheduler)).ToArray();
        var together = new long[callers][];

        CallerThreads.RunEachOnItsOwn(callers, caller => together[caller] = work[caller].RunTogetherOn(scheduler));

        Assert.Multiple(() =>
        {
            Assert.That(alone, Is.Unique);
            Assert.That(together, Is.EqualTo(alone.Select(result => Enumerable.Repeat(result, CallsEach))));
        });
    }

    // The floor every caller stands on: its own thread runs its own call's chunks, so it finishes even when
    // another caller's work holds every worker for as long as it likes. Here that work lets go only after
    // this caller is through.
    [Test]
    public void Run_WhileAnotherCallersChunksHoldEveryWorker_IsFinishedByTheCallingThread()
    {
        using var scheduler = new JobScheduler(ThreadCount);
        using var holding = new HoldingJob();
        var holder = CallerThreads.Start(() => scheduler.Run(holding, count: ThreadCount, chunkSize: 1));
        var mine = new ThreadCountingJob();
        try
        {
            holding.WaitUntilHeldChunksAre(ThreadCount);

            CallerThreads.RunEachOnItsOwn(callers: 1, _ => scheduler.Run(mine, Count, ChunkSize));
        }
        finally
        {
            holding.LetGo();
            holder.Join();
        }

        Assert.Multiple(() =>
        {
            Assert.That(mine.ChunksRunByTheCaller, Is.EqualTo(ChunkCount));
            Assert.That(mine.ChunksRunByWorkers, Is.Zero);
        });
    }

    // What share of the workers a caller gets: each worker takes its next chunk from the next call in
    // progress, so two calls with chunks waiting are dealt the workers' chunks in turn, and neither is ever
    // more than one chunk per worker ahead of the other. Both calls are in progress before any worker is
    // free (another call holds them all until then), and each caller's own thread sits in one chunk of its
    // call throughout, so every other chunk is a worker's.
    [Test]
    public void Run_WithTwoCallsInProgress_DealsTheWorkersChunksToBothInTurn()
    {
        using var scheduler = new JobScheduler(ThreadCount);
        using var holding = new HoldingJob();
        using var callersLetGo = new ManualResetEventSlim();
        var first = new DealtJob(callersLetGo);
        var second = new DealtJob(callersLetGo) { Other = first };
        first.Other = second;
        var holder = CallerThreads.Start(() => scheduler.Run(holding, count: ThreadCount, chunkSize: 1));
        holding.WaitUntilHeldChunksAre(ThreadCount);
        var callers = CallerThreads.Start(() => CallerThreads.RunEachOnItsOwn(
            callers: 2,
            caller => scheduler.Run(caller == 0 ? first : second, Count, ChunkSize)));
        try
        {
            DealtJob.WaitUntil(() => first.CallerIsInAChunk && second.CallerIsInAChunk);
            holding.LetGo();
            DealtJob.WaitUntil(() => first.ChunksRunByWorkers + second.ChunksRunByWorkers == 2 * (ChunkCount - 1));
        }
        finally
        {
            holding.LetGo();
            callersLetGo.Set();
            holder.Join();
            callers.Join();
        }

        Assert.Multiple(() =>
        {
            Assert.That(first.ChunksRunByWorkers, Is.EqualTo(ChunkCount - 1));
            Assert.That(second.ChunksRunByWorkers, Is.EqualTo(ChunkCount - 1));
            Assert.That(first.FurthestAhead, Is.LessThanOrEqualTo(ThreadCount - 1));
            Assert.That(second.FurthestAhead, Is.LessThanOrEqualTo(ThreadCount - 1));
        });
    }

    // No caller waits forever while the others keep submitting. A caller that has made its calls goes on
    // submitting until every caller has made theirs, so the last one through never sees the others pause.
    // What ends the test is that count and not a time: on a busy machine it takes longer and still ends.
    [TestCase(2)]
    [TestCase(8, Category = "Slow")] // 15 threads: about 10 ms on free cores, 1.5 s on a build server of 4.
    public void Run_WhileTheOtherCallersResubmitWithoutPause_EveryCallerFinishesItsCalls(int callers)
    {
        using var scheduler = new JobScheduler(ThreadCount);
        var resubmitting = new ResubmittingCallers(scheduler, callers);

        CallerThreads.RunEachOnItsOwn(callers, resubmitting.Call);

        Assert.That(resubmitting.CallsMade, Is.All.GreaterThanOrEqualTo(CallsEach));
    }

    /// <summary>One caller's work: a loop and a reduction over draws keyed by the caller's own seed.</summary>
    private sealed class CallerWork(int caller, Rendezvous allInsideACall)
    {
        private static readonly NamespacedId System = new("engine:shared-pool");

        private readonly DrawingJob _loop = new(new WorldSeed((ulong)caller + 1));
        private readonly DrawFoldingReduction _reduction = new(new WorldSeed((ulong)caller + 101), caller, allInsideACall);

        public long RunOn(JobScheduler scheduler)
        {
            scheduler.Run(_loop, Count, ChunkSize);
            return DrawFoldingReduction.Fold(scheduler.Reduce(_reduction, Count, ChunkSize, initial: 1L), _loop.FoldOfDraws());
        }

        public long[] RunTogetherOn(JobScheduler scheduler)
        {
            _reduction.MeetTheOtherCallers = true;
            var results = new long[CallsEach];
            for (var call = 0; call < CallsEach; call++)
            {
                results[call] = RunOn(scheduler);
            }

            return results;
        }

        private sealed class DrawingJob(WorldSeed seed) : ChunkJob
        {
            private readonly ulong[] _draws = new ulong[Count];

            public override void RunChunk(in Chunk chunk)
            {
                var source = RandomSource.ForChunk(seed, System, chunk.Index, tick: 3);
                for (var element = chunk.Start; element < chunk.End; element++)
                {
                    _draws[element] = source.NextBits();
                }
            }

            public long FoldOfDraws()
            {
                var folded = 0L;
                foreach (var draw in _draws)
                {
                    folded = DrawFoldingReduction.Fold(folded, (long)(draw >> 1));
                }

                return folded;
            }
        }

        private sealed class DrawFoldingReduction(WorldSeed seed, int caller, Rendezvous allInsideACall) : ChunkReduction<long>
        {
            private const long Multiplier = 1_000_003;

            public bool MeetTheOtherCallers { get; set; }

            // Wrapping on purpose: a test instrument that must tell every order and every draw apart.
            public static long Fold(long combined, long next) => unchecked((combined * Multiplier) + next);

            protected override long ReduceChunk(in Chunk chunk)
            {
                if (MeetTheOtherCallers && chunk.Index == 0)
                {
                    allInsideACall.Arrive(caller);
                }

                var source = RandomSource.ForChunk(seed, System, chunk.Index, tick: 4);
                var sum = 0L;
                for (var element = chunk.Start; element < chunk.End; element++)
                {
                    sum += source.NextLong(1, 1_000_000);
                }

                return sum;
            }

            protected override long Combine(long combined, long chunkPartial) => Fold(combined, chunkPartial);
        }
    }

    /// <summary>Every chunk waits, on whichever thread took it, until the test lets go.</summary>
    private sealed class HoldingJob : ChunkJob, IDisposable
    {
        // Only a broken scheduler reaches either time.
        private const int GiveUpAfterMilliseconds = 30_000;

        private readonly ManualResetEventSlim _letGo = new();
        private int _held;

        public void LetGo() => _letGo.Set();

        public void WaitUntilHeldChunksAre(int chunks)
        {
            if (!SpinWait.SpinUntil(() => Volatile.Read(ref _held) == chunks, GiveUpAfterMilliseconds))
            {
                throw new TimeoutException($"Only {Volatile.Read(ref _held)} of {chunks} chunks were ever taken.");
            }
        }

        public override void RunChunk(in Chunk chunk)
        {
            Interlocked.Increment(ref _held);
            _letGo.Wait(GiveUpAfterMilliseconds);
        }

        public void Dispose() => _letGo.Dispose();
    }

    /// <summary>
    /// Counts the chunks workers start, and writes down how far that count ever was ahead of the other
    /// call's. The calling thread's own chunk waits until the test lets go.
    /// </summary>
    private sealed class DealtJob(ManualResetEventSlim callersLetGo) : ChunkJob
    {
        // Only a broken scheduler reaches it.
        private const int GiveUpAfterMilliseconds = 30_000;

        private readonly Lock _furthestGate = new();
        private int _byWorkers;
        private volatile bool _callerIsInAChunk;

        public DealtJob? Other { get; set; }

        public bool CallerIsInAChunk => _callerIsInAChunk;

        public int ChunksRunByWorkers => Volatile.Read(ref _byWorkers);

        public int FurthestAhead { get; private set; }

        public static void WaitUntil(Func<bool> reached)
        {
            if (!SpinWait.SpinUntil(reached, GiveUpAfterMilliseconds))
            {
                throw new TimeoutException("The calls never got as far as the test waits for.");
            }
        }

        public override void RunChunk(in Chunk chunk)
        {
            if (chunk.ThreadNumber == 0)
            {
                _callerIsInAChunk = true;
                callersLetGo.Wait(GiveUpAfterMilliseconds);
                return;
            }

            var ahead = Interlocked.Increment(ref _byWorkers) - Other!.ChunksRunByWorkers;
            lock (_furthestGate)
            {
                FurthestAhead = Math.Max(FurthestAhead, ahead);
            }
        }
    }

    private sealed class ThreadCountingJob : ChunkJob
    {
        private int _byTheCaller;
        private int _byWorkers;

        public int ChunksRunByTheCaller => _byTheCaller;

        public int ChunksRunByWorkers => _byWorkers;

        public override void RunChunk(in Chunk chunk) =>
            Interlocked.Increment(ref chunk.ThreadNumber == 0 ? ref _byTheCaller : ref _byWorkers);
    }

    private sealed class ResubmittingCallers(JobScheduler scheduler, int callers)
    {
        private readonly ThreadCountingJob[] _jobs = [.. Enumerable.Range(0, callers).Select(_ => new ThreadCountingJob())];
        private int _callersThrough;

        public int[] CallsMade { get; } = new int[callers];

        public void Call(int caller)
        {
            while (CallsMade[caller] < CallsEach)
            {
                Submit(caller);
            }

            Interlocked.Increment(ref _callersThrough);
            while (Volatile.Read(ref _callersThrough) < callers)
            {
                Submit(caller);
            }
        }

        private void Submit(int caller)
        {
            scheduler.Run(_jobs[caller], Count, ChunkSize);
            CallsMade[caller]++;
        }
    }
}
