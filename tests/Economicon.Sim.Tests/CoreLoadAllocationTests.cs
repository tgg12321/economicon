// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A tick of the <c>core-load</c> world allocates nothing, on the thread that runs it or on any worker its
/// systems hand chunks to. A byte here is a byte every tick of a game would allocate: a collection during
/// play, which is the hitch the performance rule forbids. The proof runs at a size the fast tier can carry;
/// the full size is held to the same zero by <c>econ bench</c> (goal.md, *Allocation*).
/// </summary>
// Allocation.MeasureEveryThread and WorkerBytes each count single threads, so nothing else may run beside
// this fixture.
[NonParallelizable]
public class CoreLoadAllocationTests
{
    // 1,000 measured ticks after warm-up, as the goal asks, at a size and churn that keep both thread
    // counts well inside the fast tier's second even while the machine is busy: 160 entities over the four
    // archetypes, 16 removed and 16 spawned a tick in each, a field store of 64 rows, and chunks of 16, so
    // a visit cuts its pass into ten chunks for the workers to share. At 400 entities the one-thread run
    // reached the gate's second on a loaded PC (progress.md, T4).
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 1_000;
    private const int Entities = 160;
    private const int ChurnPerTick = 16;
    private const int FieldRows = 64;
    private const int ChunkSize = 16;

    // Fewer than the warm-up ticks, so every measured tick records into a trail that is already full and
    // dropping its oldest tick.
    private const int HashTicksKept = 8;

    // Both counts the goal's speed scenario is measured at: plain core-load, and core-load with its ten
    // field-bound invariants checked at the end of every tick. A check reads every row of the field store
    // and reports nothing, so a byte here is a byte every checked tick of a debug run would allocate.
    [TestCase(1, 0)]
    [TestCase(8, 0)]
    [TestCase(1, CoreLoadModule.ScenarioFieldBoundInvariants)]
    [TestCase(8, CoreLoadModule.ScenarioFieldBoundInvariants)]
    public void Advance_OfTheCoreLoadWorldAfterWarmUp_AllocatesNothingOnTheTickThreadOrAnyWorker(
        int threads, int fieldBounds)
    {
        using var jobs = new JobScheduler(threads);
        var workers = new WorkerBytes(jobs, threads);
        var module = new CoreLoadModule(Entities, ChurnPerTick, FieldRows)
        {
            FieldBoundInvariants = fieldBounds,
        };
        using var host = new CoreLoadWorld(
            module, threads, ChunkSize, hashTicks: HashTicksKept, sharedJobs: jobs);
        var world = host.Filled();
        var reusesBeforeTheChurn = world.Entities.ReuseCounters.ToArray();

        var allocated = Allocation.MeasureEveryThread(
            WarmUpTicks, MeasuredTicks, _ => world.Advance(), workers.Read);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero);
            Assert.That(allocated.OnOtherThreads, Is.Zero);

            // Nothing was skipped: every run advanced the world, and the world still churns at its size,
            // so the measured ticks were the ticks of a world under its full load.
            Assert.That(world.Tick, Is.EqualTo(module.FillTicks + WarmUpTicks + MeasuredTicks));
            Assert.That(world.Entities.LiveCount, Is.EqualTo(Entities));
            Assert.That(world.Entities.ReuseCounters.ToArray(), Is.Not.EqualTo(reusesBeforeTheChurn));

            // The invariants the case asked for were really registered and really checked: a world that
            // checked nothing would measure zero bytes whatever a check costs.
            Assert.That(world.InvariantCount, Is.EqualTo(fieldBounds));
            Assert.That(world.CheckInterval, Is.EqualTo(1));
        });
    }
}
