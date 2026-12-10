// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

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

    // The size the sweep runs where nothing says it is a hosted runner: the epic's own shape.
    private const int HostedEntities = 10_000;
    private const int HostedFieldRows = 8_192;

    // The stores a tick hashes: the three components, the field and its fold, and the entity IDs.
    private const int Stores = 6;

    private HashTrailEntry[] _onOneThread = [];

    /// <summary>
    /// The world the sweep runs. In CI it is smaller than the scenario's own shape: the three hosted runners
    /// have four cores, so thirty-two threads over 100,000 entities would take minutes there for a result
    /// that does not depend on the size. Equality, not speed, is what CI proves (work/m1-jobs/goal.md,
    /// <c>Thread-count sweep</c>); the owner's PC, where CI is not set, runs the full shape.
    /// </summary>
    private static CoreLoadModule TheWorldsLoad() =>
        string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"))
            ? new CoreLoadModule()
            : new CoreLoadModule(HostedEntities, CoreLoadModule.ScenarioChurnPerTick, HostedFieldRows);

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
        var load = TheWorldsLoad();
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
        var load = TheWorldsLoad();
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
