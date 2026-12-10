// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The thread-count sweep over a world whose systems write table stores from a parallel loop, with
/// fixed-point arithmetic and one draw of the chunk's stream per row, and fold them with an ordered
/// reduction (design section 4.5): the world's hash trail is the same on 1, 2, 8 and 32 threads.
/// </summary>
[Category("Slow")] // 32 threads on a machine whose cores are busy take seconds to meet.
public class WorldThreadSweepTests
{
    private const int Ticks = 100;

    // 157 chunks a call, the last one short: several for each of 32 threads.
    private const int Rows = 10_000;
    private const int ChunkSize = 64;

    [TestCase(2)]
    [TestCase(8)]
    [TestCase(32)]
    public void Advance_OfAWorldWhoseSystemsRunOnTheScheduler_LeavesTheTrailOneThreadLeaves(int threads)
    {
        var onOneThread = TrailOn(threads: 1);

        var trail = TrailOn(threads);

        Assert.That(trail, Is.EqualTo(onOneThread));

        // Both of the module's stores at every tick, and no tick like another: a world whose systems wrote
        // nothing, or the same thing every tick, would pass the comparison above. The world's own store of its
        // entity IDs is in the trail too, the same at every tick of a world that spawns nothing.
        var modules = trail.Where(entry => entry.Store != new NamespacedId(EntityIdStore.StoreId)).ToArray();
        Assert.That(modules, Has.Length.EqualTo(Ticks * 2));
        Assert.That(modules.Select(entry => entry.Hash).Distinct().Count(), Is.EqualTo(Ticks * 2));
    }

    private static HashTrailEntry[] TrailOn(int threads)
    {
        using var host = new WorldHost(hashTicks: Ticks, threads: threads, chunkSize: ChunkSize);
        return WorldTrail.After(host.Build([new FieldsModule(Rows)]), Ticks);
    }
}
