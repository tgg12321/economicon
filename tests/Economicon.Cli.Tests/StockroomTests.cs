// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in mod's own world state (testmods/TestMod, StockroomModule): a table store it registers and a
/// system that declares and writes it, through the public API of Economicon.Core and Economicon.Sim alone.
/// The world hashes the mod's store into its trail like any other, and holds the mod's system to what it
/// declared like any other.
/// </summary>
// Apart from the fixtures that run in parallel, as Allocation.Measure asks of a fixture that measures.
[NonParallelizable]
public class StockroomTests
{
    private const int Ticks = 7;

    // A delivery comes every third tick, the first in tick 0: the only ticks the mod's system writes in.
    private static readonly int[] DeliveryTicks = [0, 3, 6];

    // Three deliveries, each putting one crate more on a shelf than on the shelf before it.
    private static readonly long[] CratesAfterThreeDeliveries = [3, 6, 9, 12];

    [Test]
    public void World_OfTheModsStockroom_RecordsTheModsStoreInItsHashTrailAtEveryTick()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics, new StockroomModule());

        Advance(world, Ticks);

        Assert.That(
            StockInTheTrailOf(world).Select(entry => entry.Tick), Is.EqualTo(Enumerable.Range(0, Ticks)));
    }

    [Test]
    public void World_OfTheModsStockroom_ChangesTheStoresHashOnTheTicksTheModsSystemWritesAndOnNoOther()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics, new StockroomModule());

        // Read between ticks, by the host: the hash of the store as the mod registered it, written by nobody.
        var unwritten = world.GetStore(StockroomModule.Stock).Hash();
        Advance(world, Ticks);

        var hashes = StockInTheTrailOf(world).Select(entry => entry.Hash).Prepend(unwritten).ToArray();
        Assert.That(
            Enumerable.Range(0, Ticks).Where(tick => hashes[tick + 1] != hashes[tick]), Is.EqualTo(DeliveryTicks));
    }

    [Test]
    public void World_OfTheModsStockroom_HoldsWhatTheModsSystemWrote()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics, new StockroomModule());

        Advance(world, Ticks);

        var stock = (TableStore)world.GetStore(StockroomModule.Stock);
        Assert.That(stock.Read<long>(StockroomModule.CratesColumn).ToArray(), Is.EqualTo(CratesAfterThreeDeliveries));
    }

    // The same failure an engine system gets (Economicon.Sim.Tests, WorldStoreAccessTests): the world's check
    // knows a system by what it declared, not by whose it is.
    [Test]
    public void Advance_WhenTheModsSystemWritesItsStoreWithoutDeclaringIt_FailsNamingTheSystemTheStoreAndTheWrite()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics, new StockroomModule(declaresItsWrite: false));

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(
            failure.Message,
            Does.Contain($"'{StockroomModule.System}'").And.Contain($"'{StockroomModule.Stock}'").And.Contain("writes"));
    }

    [Test]
    public void Advance_OfAWorldWithTheModsStockroom_AfterWarmUp_AllocatesNothing()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics, new StockroomModule());

        var allocated = Allocation.Measure(warmUpRuns: 100, measuredRuns: 1_000, _ => world.Advance());

        Assert.That(allocated, Is.Zero);
    }

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    // The trail's entries for the mod's store, oldest tick first: the order the trail is read in.
    private static HashTrailEntry[] StockInTheTrailOf(World world) =>
        [.. Enumerable.Range(0, world.HashTrail.Count)
            .Select(index => world.HashTrail[index])
            .Where(entry => entry.Store == StockroomModule.Stock)];

    // A world of the mod's module alone, built the way any host builds one and checking store access as
    // every world does unless its host says not to.
    private static World WorldOf(MetricSampler metrics, StockroomModule stockroom)
    {
        var time = TimeProvider.System;
        return new WorldBuilder([stockroom])
        {
            Seed = new WorldSeed(7),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),

            // No system of this world splits its work: a scheduler of the calling thread alone makes no
            // thread, so nothing is left to dispose.
            Jobs = new JobScheduler(threadCount: 1),
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
        }.Build();
    }
}
