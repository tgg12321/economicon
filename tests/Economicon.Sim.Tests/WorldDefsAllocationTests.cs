// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Reading content costs a tick nothing: a system that reads defs by slot and by reference, on the thread
/// that runs the tick and on every worker its chunks are split over, allocates no byte at all. A byte here
/// is a byte a game would allocate every tick it looks anything up in its content, which is the collection
/// the performance rule forbids.
/// </summary>
// Allocation.MeasureEveryThread and WorkerBytes each count single threads, so nothing else may run beside
// this fixture.
[NonParallelizable]
public class WorldDefsAllocationTests
{
    // The same shape as the core-load allocation proof: 1,000 measured ticks after warm-up, at a size both
    // thread counts stay well inside the fast tier's second at even on a busy PC.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 1_000;
    private const int Rows = 64;
    private const int ChunkSize = 16;

    [TestCase(1)]
    [TestCase(8)]
    public void Advance_OfASystemReadingDefsBySlotAndByReference_AllocatesNothingOnTheTickThreadOrAnyWorker(
        int threads)
    {
        using var jobs = new JobScheduler(threads);
        var workers = new WorkerBytes(jobs, threads);
        var stock = new StockModule(Rows);
        using var host = new WorldHost(chunkSize: ChunkSize, sharedJobs: jobs) { Defs = SampleContent.Loaded() };
        var world = host.Build([stock]);

        var allocated = Allocation.MeasureEveryThread(
            WarmUpTicks, MeasuredTicks, _ => world.Advance(), workers.Read);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero);
            Assert.That(allocated.OnOtherThreads, Is.Zero);

            // Nothing was skipped: every tick read the content and wrote what it read into both the store
            // and the entities that were spawned on the first tick.
            Assert.That(world.Tick, Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(world.Entities.LiveCount, Is.EqualTo(stock.Holders));
            Assert.That(stock.Stock.Read<long>(StockModule.CountColumn).ToArray(), Is.All.Positive);
        });
    }
}
