// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What `econ bench` makes of a scenario whose tick runs on a job scheduler: the shape of the parallel work
/// it says it does, the bytes it counted on the scheduler's other threads, and a limit on its median as a
/// share of another scenario's of the same pass, which is how "8 threads take at most half the time of 1" is
/// said (work/m1-jobs/goal.md, *Done when*, "Benchmark: jobs-load"). Measured on <see cref="TestBench"/>, so
/// every number is the same on every machine.
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class BenchParallelScenarioTests
{
    // Design section 9: 1 a scenario failed.
    private const int ScenarioFailed = 1;

    private const string FileName = "baselines.jsonl";

    private const string OneThread = "test:one-thread";
    private const string EightThreads = "test:eight-threads";

    // The one-thread scenario's every tick, and the limit the eight-thread one declares against it: half.
    private const long OneThreadMicroseconds = 50;
    private const int HalfOfIt = 50;

    private static readonly ParallelWork EightThreadsOfWork = new(ThreadCount: 8, ChunkSize: 1_024, ChunkCount: 977);

    // A pool of two threads and sixteen chunks a tick, so the one worker takes chunks of every tick while
    // the thread that made the call takes the rest.
    private const int WorkerThreads = 2;
    private const int ChunksOfATick = 16;

    // Bytes enough that a chunk's array is no rounding of the runtime's allocation: the count is in bytes.
    private const int ChunkBytes = 1_024;

    [Test]
    public void BenchJson_AScenarioThatSaysItsParallelWork_CarriesItsThreadsChunkSizeAndChunkCount()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var run = TestBench.Run(["bench", "test", "--json", "--baselines", path], clock => Pair(clock, 20));

        using var report = JsonDocument.Parse(run.Output);
        var scenarios = report.RootElement.GetProperty("scenarios");
        var work = scenarios[1].GetProperty("parallelWork");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero);
            Assert.That(work.GetProperty("threadCount").GetInt32(), Is.EqualTo(8));
            Assert.That(work.GetProperty("chunkSize").GetInt32(), Is.EqualTo(1_024));
            Assert.That(work.GetProperty("chunkCount").GetInt32(), Is.EqualTo(977));

            // A scenario that says nothing about parallel work carries none, as one with no baseline carries
            // none: the field is there and empty.
            Assert.That(scenarios[0].GetProperty("parallelWork").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(scenarios[0].GetProperty("medianLimit").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // 20 of 50 microseconds is 0.4 and 25 is exactly the half the limit allows.
    [TestCase(20, 0.4)]
    [TestCase(25, 0.5)]
    public void Bench_AMedianWithinItsLimitOfAnotherScenarios_ReportsTheRatioAndItsLimit_AndExitsZero(
        long microseconds, double ratio)
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], clock => Pair(clock, microseconds));
        var asText = TestBench.Run(["bench", "test", "--baselines", path], clock => Pair(clock, microseconds));

        using var report = JsonDocument.Parse(asJson.Output);
        var limit = report.RootElement.GetProperty("scenarios")[1].GetProperty("medianLimit");
        Assert.Multiple(() =>
        {
            Assert.That(asJson.ExitCode, Is.Zero);
            Assert.That(limit.GetProperty("ofScenario").GetString(), Is.EqualTo(OneThread));
            Assert.That(limit.GetProperty("ofMedianNanoseconds").GetInt64(), Is.EqualTo(50_000));
            Assert.That(limit.GetProperty("ratio").GetDouble(), Is.EqualTo(ratio));
            Assert.That(limit.GetProperty("limit").GetDouble(), Is.EqualTo(0.5));
            Assert.That(asText.ExitCode, Is.Zero);
            Assert.That(
                asText.Output,
                Does.Contain(
                    $"        {EightThreads}: the median of {microseconds * 1_000} ns is "
                    + $"{ratio:0.000} of {OneThread}'s median of 50000 ns; its limit is 0.5."));
        });
    }

    // The exit the goal asks for, with stub measurements: 26 of 50 microseconds is over half.
    [Test]
    public void Bench_AMedianOverItsLimitOfAnotherScenarios_FailsTheScenario_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], clock => Pair(clock, 26));
        var asText = TestBench.Run(["bench", "test", "--baselines", path], clock => Pair(clock, 26));

        const string Failure =
            EightThreads + ": the median of 26000 ns is over its limit of 50 % of " + OneThread
            + "'s median of 50000 ns.";
        using var report = JsonDocument.Parse(asJson.Output);
        var scenarios = report.RootElement.GetProperty("scenarios");
        Assert.Multiple(() =>
        {
            Assert.That(asJson.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(report.RootElement.GetProperty("failed").GetInt32(), Is.EqualTo(1));

            // The scenario the limit is read against is not the one that failed.
            Assert.That(scenarios[0].GetProperty("passes").GetBoolean(), Is.True);
            Assert.That(scenarios[1].GetProperty("passes").GetBoolean(), Is.False);
            Assert.That(scenarios[1].GetProperty("failures")[0].GetString(), Is.EqualTo(Failure));
            Assert.That(scenarios[1].GetProperty("medianLimit").GetProperty("ratio").GetDouble(), Is.EqualTo(0.52));
            Assert.That(asText.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(asText.Output, Does.Contain("FAILED  " + EightThreads).And.Contain("        " + Failure));
        });
    }

    // A limit is read against a median of the same pass, so the scenario it names has to have run by then:
    // one that is not in the suite, or comes after, leaves nothing to read it against, and that is a failure
    // rather than a limit quietly not checked.
    [Test]
    public void Bench_AMedianLimitedByAScenarioThatDidNotRunBeforeIt_FailsTheScenarioSayingSo_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var run = TestBench.Run(
            ["bench", "test", "--baselines", path],
            clock => [Limited(clock, 20), TestBench.FiftyMicrosecondTicks(clock, OneThread)]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(
                run.Output,
                Does.Contain(
                    $"        {EightThreads}: its median is limited to 50 % of {OneThread}'s, which did not "
                    + "run before it in this pass, so nothing says whether it is within the limit."));
        });
    }

    // A tick thread cannot read another thread's byte count, so a scenario that hands work to other threads
    // counts their bytes itself and the verb holds the sum to the zero-byte rule.
    [Test]
    public void Bench_AScenarioThatCountedBytesOnOtherThreadsInItsMeasuredTicks_FailsOnThem_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        // 64 bytes on another thread in every tick, warm-up ticks too: only the measured hundred count.
        BenchmarkScenario[] CountingOnOtherThreads(FakeClock clock)
        {
            var onOtherThreads = 0L;
            return
            [
                new BenchmarkScenario(
                    OneThread, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                    _ =>
                    {
                        onOtherThreads = 0;
                        return _ =>
                        {
                            onOtherThreads += 64;
                            clock.Advance(OneThreadMicroseconds - 1);
                        };
                    })
                {
                    AllocatedOnOtherThreads = () => onOtherThreads,
                },
            ];
        }

        var run = TestBench.Run(["bench", "test", "--baselines", path], CountingOnOtherThreads);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(run.Output, Does.Contain("hitches 0, bytes 6400"));
            Assert.That(
                run.Output,
                Does.Contain(
                    $"        {OneThread}: the measured ticks allocated 6400 bytes on the tick's thread and "
                    + "the threads the scenario counts itself, where the budget is zero."));
        });
    }

    // The bytes of a parallel tick are not all on the thread that runs it: a chunk that allocates does it on
    // whichever of the pool's threads took the chunk, and no other thread can read that thread's count. This
    // scenario allocates on the workers alone, so every byte the verb reports is one a worker allocated, and
    // the count above zero is confirmed by a second pass as any is (goal.md, *Done when*, "Allocation").
    [Test]
    public void Bench_AScenarioWhoseChunksAllocateOnItsWorkers_FailsOnThoseBytes_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);
        using var jobs = new JobScheduler(WorkerThreads);
        var workers = new WorkerBytes(jobs, WorkerThreads);
        var job = new AllocatingOnTheWorkers();

        BenchmarkScenario[] AllocatingOnItsWorkers(FakeClock clock) =>
        [
            new BenchmarkScenario(
                OneThread, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                _ => _ =>
                {
                    job.NextTick();
                    jobs.Run(job, ChunksOfATick, chunkSize: 1);
                    clock.Advance(OneThreadMicroseconds - 1);
                })
            {
                AllocatedOnOtherThreads = workers.Read,
            },
        ];

        var run = TestBench.Run(["bench", "test", "--baselines", path], AllocatingOnItsWorkers);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));

            // Bytes the tick thread never allocated: it only hands the chunks over.
            Assert.That(run.Output, Does.Match(@"allocated [1-9][0-9]* bytes on the tick's thread and"));
            Assert.That(
                run.Output,
                Does.Contain("the threads the scenario counts itself, where the budget is zero."));

            // A worker ran a chunk of every tick, so every measured tick allocated on one, and the count
            // over zero was read twice: the verb ran the whole scenario a second time to tell a race from
            // ticks that really allocate.
            Assert.That(job.ChunksRunOnAWorker, Is.AtLeast(2 * (TestBench.WarmUpTicks + TestBench.MeasuredTicks)));
            Assert.That(job.Chunks, Is.EqualTo(2 * (TestBench.WarmUpTicks + TestBench.MeasuredTicks) * ChunksOfATick));
        });
    }

    // A drawn scenario that loads while it draws reports the loading threads' bytes and is judged on its
    // frame thread's own (BenchmarkScenario.TickThreadMustAllocateNothing): the two flags together are what
    // the combined frame declares, and a byte raised on the frame thread while the loading runs fails the run
    // (work/m4-frame-bench/goal.md, "Loading and refill remain inside the measured proof").
    [Test]
    public void Bench_AFrameThreadThatAllocatesWhileItsOtherThreadsLoad_FailsOnItsOwnBytes_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path)
            .Record(
                TestBench.Machine, OneThread, new ScenarioBaseline(50_000, 50_000, 50_000),
                TestBench.BesideTheRestOfItsSuite);
        object? kept = null;
        var onTheLoadingThreads = 0L;

        BenchmarkScenario[] LoadingAndAllocatingOnTheFrameThread(FakeClock clock) =>
        [
            new(
                OneThread, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                _ =>
                {
                    onTheLoadingThreads = 0;
                    return _ =>
                    {
                        onTheLoadingThreads += ChunkBytes;
                        kept = new byte[ChunkBytes];
                        clock.Advance(OneThreadMicroseconds - 1);
                    };
                })
            {
                MayAllocate = true,
                TickThreadMustAllocateNothing = true,
                AllocatedOnOtherThreads = () => onTheLoadingThreads,
            },
        ];

        var run = TestBench.Run(["bench", "test", "--baselines", path], LoadingAndAllocatingOnTheFrameThread);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.Not.Null);
            Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(
                run.Output,
                Does.Match(
                    @"allocated [1-9][0-9]* bytes on the tick's thread alone, where the budget is zero\."));
        });
    }

    private static string BaselinesOfBoth(BaselinesFolder folder)
    {
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, OneThread, new ScenarioBaseline(50_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, EightThreads, new ScenarioBaseline(20_000, 20_000, 20_000),
            TestBench.BesideTheRestOfItsSuite);
        return path;
    }

    // An array for each chunk a worker runs, kept in the job so no allocation is elided. The calling
    // thread's chunks allocate nothing, so every byte of a tick is a byte of a worker - and its chunks wait
    // for a worker to run one, so a tick the caller drained alone, which would allocate nothing and leave
    // the verb nothing to count, cannot happen.
    private sealed class AllocatingOnTheWorkers : ChunkJob
    {
        // Far longer than a worker takes to wake on the busiest machine, and only ever reached by a pool
        // that runs nothing on its worker: a passing test never waits on it (CallerThreads does the same).
        private const long GiveUpAfterMilliseconds = 30_000;

        private readonly byte[]?[] _kept = new byte[ChunksOfATick][];
        private int _chunks;
        private int _chunksOnAWorker;
        private bool _aWorkerRanAChunk;

        /// <summary>The chunks of every tick of every pass, which says the ticks really ran.</summary>
        public int Chunks => Volatile.Read(ref _chunks);

        /// <summary>The chunks a worker took, which says the bytes were allocated where no caller sees them.</summary>
        public int ChunksRunOnAWorker => Volatile.Read(ref _chunksOnAWorker);

        /// <summary>Called between two calls: the next tick waits for a worker of its own again.</summary>
        public void NextTick() => Volatile.Write(ref _aWorkerRanAChunk, false);

        public override void RunChunk(in Chunk chunk)
        {
            Interlocked.Increment(ref _chunks);
            if (chunk.ThreadNumber == 0)
            {
                WaitForAWorkerToRunAChunk();
                return;
            }

            Interlocked.Increment(ref _chunksOnAWorker);
            _kept[chunk.Index] = new byte[ChunkBytes];
            Volatile.Write(ref _aWorkerRanAChunk, true);
        }

        // Throws a TimeoutException when no worker of the pool ran a chunk of this tick.
        private void WaitForAWorkerToRunAChunk()
        {
            var giveUpAt = Environment.TickCount64 + GiveUpAfterMilliseconds;
            while (!Volatile.Read(ref _aWorkerRanAChunk))
            {
                if (Environment.TickCount64 > giveUpAt)
                {
                    throw new TimeoutException("No worker of the pool ran a chunk of the tick.");
                }

                Thread.Yield();
            }
        }
    }

    // The one-thread scenario first, as a limit needs: the eight-thread one is read against its median.
    private static BenchmarkScenario[] Pair(FakeClock clock, long microsecondsOnEightThreads) =>
        [TestBench.FiftyMicrosecondTicks(clock, OneThread), Limited(clock, microsecondsOnEightThreads)];

    private static BenchmarkScenario Limited(FakeClock clock, long microseconds) =>
        new(
            EightThreads, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
            _ => _ => clock.Advance(microseconds - 1))
        {
            ParallelWork = EightThreadsOfWork,
            MedianLimit = new MedianLimit(OneThread, HalfOfIt),
        };
}
