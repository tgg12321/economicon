// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Eight <c>core-load</c> worlds in one process on one shared worker pool (the epic's <c>Many worlds</c>
/// item): each leaves the hash trail its seed leaves when it is the only world running, and no two seeds
/// leave the same trail. Nothing one world's chunks compute reaches another's, and no world's state hangs off
/// a static.
/// </summary>
[Category("Slow")] // Sixteen runs of two hundred ticks: the eight worlds together, then each one alone.
public class CoreLoadManyWorldsTests
{
    private const int Ticks = 100;

    /// <summary>The worlds, which are also their seeds: 1 to 8 (the owner lowered the epic's 64 to 8).</summary>
    private const int Worlds = 8;

    /// <summary>The threads of the one pool all eight share, whatever the machine has.</summary>
    private const int PoolThreads = 8;

    // What only a pool that never lets a world's call end can reach, on the slowest runner at full size.
    private static readonly TimeSpan Stuck = TimeSpan.FromMinutes(10);

    private HashTrailEntry[][] _alone = [];

    // Once for the fixture: the eight trails both tests are judged against cost a run each.
    [OneTimeSetUp]
    public void RunEachSeedAlone() => _alone = [.. Seeds().Select(TrailOfAWorldAlone)];

    [Test]
    public void Advance_OfEightCoreLoadWorldsOnOneSharedPool_GivesEachTheTrailItsSeedGivesAlone()
    {
        var together = TrailsOfEightWorldsOnOnePool();

        Assert.That(together, Is.EqualTo(_alone));
    }

    [Test]
    public void Advance_OfACoreLoadWorldPerSeed_LeavesEverySeedADifferentTrail()
    {
        var fingerprints = _alone.Select(Fingerprint);

        Assert.That(fingerprints.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(Worlds));
    }

    private static IEnumerable<ulong> Seeds() => Enumerable.Range(1, Worlds).Select(seed => (ulong)seed);

    // Every hash of the trail in order: two worlds whose trails differ anywhere differ here.
    private static string Fingerprint(HashTrailEntry[] trail) =>
        string.Join(',', trail.Select(entry => entry.Hash));

    /// <summary>The trail a world of <paramref name="seed"/> leaves with no other world in the process.</summary>
    private static HashTrailEntry[] TrailOfAWorldAlone(ulong seed)
    {
        var load = CoreLoadSize.TheWorldsLoad();
        using var host = HostOf(load, seed);
        return Advanced(host);
    }

    /// <summary>
    /// The eight worlds' trails, each world ticked on a thread of its own and all eight let go at the same
    /// moment, so their chunks are in the one pool together.
    /// </summary>
    private static HashTrailEntry[][] TrailsOfEightWorldsOnOnePool()
    {
        using var pool = new JobScheduler(PoolThreads);
        var hosts = Seeds().Select(seed => HostOf(CoreLoadSize.TheWorldsLoad(), seed, pool)).ToArray();
        try
        {
            using var allReady = new Barrier(Worlds);
            var advancing = hosts
                .Select(host => Task.Factory.StartNew(
                    () =>
                    {
                        Assert.That(allReady.SignalAndWait(Stuck), Is.True, "a world's thread never started");
                        return Advanced(host);
                    },
                    CancellationToken.None,
                    TaskCreationOptions.LongRunning,
                    TaskScheduler.Default))
                .ToArray();

            Assert.That(Task.WaitAll(advancing, Stuck), Is.True, "a world never finished its ticks");
            return advancing.Select(advanced => advanced.Result).ToArray();
        }
        finally
        {
            Array.ForEach(hosts, host => host.Dispose());
        }
    }

    private static CoreLoadWorld HostOf(CoreLoadModule load, ulong seed, JobScheduler? pool = null) =>
        new(
            load,
            PoolThreads,
            CoreLoadModule.ScenarioChunkSize,
            hashTicks: load.FillTicks + Ticks,
            seed: seed,
            sharedJobs: pool);

    // The fill ticks and the measured ticks, all on the thread that asks: a world's trail covers both.
    private static HashTrailEntry[] Advanced(CoreLoadWorld host) =>
        WorldTrail.After(host.Filled(), Ticks);
}
