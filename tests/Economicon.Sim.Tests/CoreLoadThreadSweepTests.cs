// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The thread-count sweep over the <c>core-load</c> world (the epic's <c>Threads</c> item): ten systems that
/// visit 100,000 entities in parallel chunks with fixed-point arithmetic and one draw of each chunk's own
/// stream, a table store written in chunks and folded by an ordered reduction, and 1,000 spawns and 1,000
/// removals a tick leave the same hash trail on 1, 2, 8 and 32 threads.
/// </summary>
[Category("Slow")] // Two hundred ticks of a hundred thousand entities, four times over.
public class CoreLoadThreadSweepTests
{
    private const int Ticks = 100;

    // The stores a tick hashes: the three components, the field and its fold, and the entity IDs.
    private const int Stores = 6;

    private HashTrailEntry[] _onOneThread = [];

    // Once for the fixture: the trail every thread count is compared against costs a run of its own.
    [OneTimeSetUp]
    public void RunItOnOneThread() => _onOneThread = TrailOn(threads: 1);

    [TestCase(2)]
    [TestCase(8)]
    [TestCase(32)]
    public void Advance_OfTheCoreLoadWorld_LeavesTheTrailOneThreadLeaves(int threads)
    {
        var trail = TrailOn(threads);

        Assert.That(trail, Is.EqualTo(_onOneThread));
    }

    [Test]
    public void Advance_OfTheCoreLoadWorld_HashesEveryStoreEveryTick_AndNoTickLikeAnother()
    {
        var load = CoreLoadSize.TheWorldsLoad();
        var ticks = load.FillTicks + Ticks;

        // Every store at every tick, and no tick's field like another's: a world whose systems wrote nothing,
        // or the same thing every tick, would pass the comparison above.
        Assert.Multiple(() =>
        {
            Assert.That(_onOneThread, Has.Length.EqualTo(ticks * Stores));
            Assert.That(FieldHashes(_onOneThread).Distinct().Count(), Is.EqualTo(ticks));
        });
    }

    private static IEnumerable<ulong> FieldHashes(HashTrailEntry[] trail) =>
        trail.Where(entry => entry.Store == CoreLoadModule.FieldId).Select(entry => entry.Hash);

    private static HashTrailEntry[] TrailOn(int threads)
    {
        var load = CoreLoadSize.TheWorldsLoad();
        using var host = new CoreLoadWorld(
            load, threads, CoreLoadModule.ScenarioChunkSize, hashTicks: load.FillTicks + Ticks);
        var world = host.Filled();
        for (var tick = 0; tick < Ticks; tick++)
        {
            world.Advance();
        }

        var trail = new HashTrailEntry[world.HashTrail.Count];
        for (var entry = 0; entry < trail.Length; entry++)
        {
            trail[entry] = world.HashTrail[entry];
        }

        return trail;
    }
}
