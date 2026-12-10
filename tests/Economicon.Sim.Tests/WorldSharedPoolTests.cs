// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Many worlds share one job scheduler because their host hands them the same one (design section 4.5): no
/// pool is a static, and nothing one world's chunks compute reaches another's.
/// </summary>
public class WorldSharedPoolTests
{
    private const int Ticks = 100;

    // 32 chunks a call, the last one short: enough for every thread of the pool to take chunks of both
    // worlds, and few enough rows for the fast tier.
    private const int Rows = 2_000;
    private const int ChunkSize = 64;
    private const int PoolThreads = 4;

    // What only a pool that never lets a world's call end can reach.
    private static readonly TimeSpan Stuck = TimeSpan.FromSeconds(30);

    [Test]
    public void Advance_OfTwoWorldsOnOneSharedPoolFromTwoThreads_GivesEachTheTrailItsSeedGivesAlone()
    {
        using var pool = new JobScheduler(PoolThreads);
        using var firstHost = HostOf(seed: 1, pool);
        using var secondHost = HostOf(seed: 2, pool);
        var first = firstHost.Build([new FieldsModule(Rows)]);
        var second = secondHost.Build([new FieldsModule(Rows)]);

        AdvanceTogether(first, second);

        var firstTrail = WorldTrail.Of(first);
        var secondTrail = WorldTrail.Of(second);
        Assert.That(firstTrail, Is.EqualTo(TrailOfAWorldAlone(seed: 1)));
        Assert.That(secondTrail, Is.EqualTo(TrailOfAWorldAlone(seed: 2)));
        Assert.That(firstTrail, Is.Not.EqualTo(secondTrail));

        // Both of the module's stores and the world's own store of its entity IDs at every tick: a world that
        // had recorded nothing would pass the comparisons above.
        Assert.That(firstTrail, Has.Length.EqualTo(Ticks * 3));
    }

    private static WorldHost HostOf(ulong seed, JobScheduler? pool = null) =>
        new(seed, hashTicks: Ticks, chunkSize: ChunkSize, sharedJobs: pool);

    // The same seed on a scheduler of its own with no worker: every chunk on the one thread, in chunk order.
    private static HashTrailEntry[] TrailOfAWorldAlone(ulong seed)
    {
        using var host = HostOf(seed);
        return WorldTrail.After(host.Build([new FieldsModule(Rows)]), Ticks);
    }

    // Each world on a thread of its own, both let go at the same moment so their calls overlap.
    private static void AdvanceTogether(World first, World second)
    {
        using var bothReady = new Barrier(participantCount: 2);
        var advancing = new[] { first, second }
            .Select(world => Task.Factory.StartNew(
                () =>
                {
                    Assert.That(bothReady.SignalAndWait(Stuck), Is.True, "the other world's thread never started");
                    WorldTrail.After(world, Ticks);
                },
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default))
            .ToArray();

        Assert.That(Task.WaitAll(advancing, Stuck), Is.True, "a world never finished its ticks");
    }
}
