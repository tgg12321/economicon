// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>jobs-load</c> scenario's tick: an ordered reduction over the tick's elements on a job scheduler of
/// the thread count it is handed, each chunk drawing from its own stream, and what the ticks fold into.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class JobsLoadTests
{
    // The tick these tests run: 98 chunks, the last one the remainder, which a Debug build folds in about a
    // millisecond. The scenario's own million elements are pinned by the slow test in EngineSuiteTests.
    private const int Elements = 100_000;
    private const int ChunkSize = 1_024;
    private const int ChunkCount = 98;

    // What the scenario's streams are keyed by, restated here: the reference below is written from the
    // scenario's definition (work/m1-jobs/questions.md, A9) and not read off the load.
    private static readonly WorldSeed Seed = new(1);
    private static readonly NamespacedId ReducingSystem = new("engine:jobs-load");

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 3;
    private const int MeasuredTicks = 5;

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    [TestCase(32, Category = "Slow")] // 20 ms on free cores; 1.0 to 1.4 s when other work holds them (progress.md, T5).
    public void RunTick_OnAnyNumberOfThreads_FoldsWhatOneThreadFoldsOverTheSameChunksFirstToLast(int threadCount)
    {
        using var load = new JobsLoad(threadCount, Elements, ChunkSize);

        load.RunTick(tick: 0);
        load.RunTick(tick: 1);

        var alone = unchecked(FoldedByOneThreadAlone(tick: 0) + FoldedByOneThreadAlone(tick: 1));
        Assert.Multiple(() =>
        {
            Assert.That(load.Accumulated, Is.EqualTo(alone));

            // A tick that keyed its streams by anything but its own number would fold the first tick twice.
            Assert.That(load.Accumulated, Is.Not.EqualTo(unchecked(2 * FoldedByOneThreadAlone(tick: 0))));
        });
    }

    [Test]
    public void Shape_OfALoad_IsTheThreadsItWasHandedAndTheChunksItsElementsCutInto()
    {
        using var load = new JobsLoad(threadCount: 2, Elements, ChunkSize);

        Assert.Multiple(() =>
        {
            Assert.That(load.Work, Is.EqualTo(new ParallelWork(ThreadCount: 2, ChunkSize, ChunkCount)));
            Assert.That(load.Accumulated, Is.Zero);
        });
    }

    // The scenario's own size is a million elements in chunks of 1,024, the size T1 measured (A9).
    [Test]
    public void Shape_OfTheScenariosOwnLoad_IsAMillionElementsInChunksOf1024()
    {
        using var load = new JobsLoad(threadCount: 1);

        Assert.Multiple(() =>
        {
            Assert.That(JobsLoad.ElementsPerTick, Is.EqualTo(1_000_000));
            Assert.That(load.Work, Is.EqualTo(new ParallelWork(ThreadCount: 1, ChunkSize: 1_024, ChunkCount: 977)));

            // What the suite declares for the scenario before any load is made is the same shape.
            Assert.That(JobsLoad.ScenarioWorkOn(threadCount: 1), Is.EqualTo(load.Work));
        });
    }

    [TestCase(0, Elements, ChunkSize, "threadCount")]
    [TestCase(1, 0, ChunkSize, "elements")]
    [TestCase(1, Elements, 0, "chunkSize")]
    public void Constructor_ALoadOfNoThreadsElementsOrChunks_ThrowsNamingWhichItWas(
        int threadCount, int elements, int chunkSize, string named)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => new JobsLoad(threadCount, elements, chunkSize).Dispose());

        Assert.That(thrown.ParamName, Is.EqualTo(named));
    }

    // The caller's count covers the whole call. A worker's bytes are unseen by it, so the load counts them
    // itself, each thread reading its own count (work/m1-jobs/questions.md, A10), and that count is what
    // econ bench adds to the tick thread's.
    [TestCase(1)]
    [TestCase(8)]
    public void RunTick_AfterWarmUp_AllocatesNothingOnTheCallerOrOnAnyWorker(int threadCount)
    {
        using var load = new JobsLoad(threadCount, Elements, ChunkSize);
        var onTheWorkersBefore = 0L;

        var onTheCaller = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick =>
        {
            if (tick == WarmUpTicks)
            {
                onTheWorkersBefore = load.AllocatedOnWorkers;
            }

            load.RunTick(tick);
        });

        Assert.Multiple(() =>
        {
            Assert.That(onTheCaller, Is.Zero);
            Assert.That(load.AllocatedOnWorkers - onTheWorkersBefore, Is.Zero);

            // The folds of all eight ticks: proof the measured calls really ran.
            Assert.That(load.Accumulated, Is.Not.Zero);
        });
    }

    // The fold one thread makes by hand, with no scheduler: each chunk's own stream, one draw, one Fixed64
    // multiply and an add per element, and the partials folded first to last by a combine that depends on
    // the order.
    private static ulong FoldedByOneThreadAlone(long tick)
    {
        var folded = 0L;
        for (int chunk = 0, start = 0; start < Elements; chunk++, start += ChunkSize)
        {
            var source = RandomSource.ForChunk(Seed, ReducingSystem, chunk, tick);
            var partial = 0L;
            for (var element = start; element < int.Min(Elements, start + ChunkSize); element++)
            {
                partial += ((Fixed64)((element % 1_000) + 1L) * source.NextFraction()).Raw;
            }

            folded = (folded >> 1) + partial;
        }

        return unchecked((ulong)folded);
    }
}
