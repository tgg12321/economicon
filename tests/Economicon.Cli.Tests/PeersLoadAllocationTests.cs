// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A tick of the multi-peer load: four <c>core-load</c> worlds played as the four peers of one game at a turn
/// delay of two, each gathering the tick's turn, advancing its world over the shared pool of eight workers and
/// comparing every store of its state with peer 0's, all without allocating a byte on any of those threads.
/// Every tick of a peered run takes this path, so a byte here is a collection during play - the hitch the
/// performance rule forbids (work/m2-multi-peer-checks/goal.md, *Performance*). At the scenario's shape and a
/// fraction of its size, so the proof stays in the fast tier: a tick visits, churns, folds, hashes and
/// compares the same way at any size (CoreLoadModule).
/// </summary>
// Allocation.MeasureEveryThread and WorkerBytes each count single threads, so nothing else may run beside
// this fixture.
[NonParallelizable]
public class PeersLoadAllocationTests
{
    private const int WarmUpTicks = 20;
    private const int MeasuredTicks = 100;

    // The pool of the load, which all four peers split their chunks across (EngineSuite.CoreLoadWorlds.cs).
    private const int Threads = EngineSuite.CoreLoadThreads;

    // Eight chunks for each of a world's twelve chunked passes, so every one of the eight workers is handed
    // work by every peer and the bytes of all eight are read: entities and field rows of eight times the
    // scenario's chunk size, and a churn that spreads over the four archetypes.
    private const int Entities = 8 * CoreLoadModule.ScenarioChunkSize;
    private const int FieldRows = 8 * CoreLoadModule.ScenarioChunkSize;
    private const int ChurnPerTick = CoreLoadModule.ScenarioChunkSize;

    [Test]
    public void RunTick_OfFourCoreLoadWorldsPlayedAsFourPeers_AllocatesNothingOnAnyThread()
    {
        using var jobs = new JobScheduler(Threads);
        var workers = new WorkerBytes(jobs, Threads);
        using var peers = new CoreLoadPeers(
            new CoreLoadModule(Entities, ChurnPerTick, FieldRows), jobs, TimeProvider.System, peered: true,
            MeasuredTicks).Filled();

        var allocated = Allocation.MeasureEveryThread(
            WarmUpTicks, MeasuredTicks, _ => peers.RunTick(), workers.Read);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero);
            Assert.That(allocated.OnOtherThreads, Is.Zero);

            // Nothing was skipped: every peer compared its state with peer 0's at every tick of the
            // measurement and the warm-up, and all four agreed throughout.
            Assert.That(peers.CheckpointsCompared, Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(peers.MismatchCount, Is.Zero);
            Assert.That(peers.LiveEntityCount, Is.EqualTo(CoreLoadPeers.Peers * (long)Entities));
        });
    }
}
