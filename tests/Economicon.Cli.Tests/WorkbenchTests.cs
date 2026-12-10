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
/// The stand-in mod's entities (testmods/TestMod, OrdersModule): a component it registers under its own pack
/// and a system that places and takes off orders through the world's command buffer, through the public API
/// of Economicon.Core and Economicon.Sim alone. The world hands out and takes back the entity IDs, applies
/// the mod's commands in its own sorted order, and hashes the mod's component into its trail like the
/// engine's own.
/// </summary>
// Apart from the fixtures that run in parallel, as Allocation.Measure asks of a fixture that measures.
[NonParallelizable]
public class WorkbenchTests
{
    // The orders of one tick, and the ticks of them the bench holds at once: three a tick for two ticks.
    private const int OnTheBench = OrdersModule.OrdersPerTick * OrdersModule.TicksAnOrderTakes;

    // The ticks that fill the bench without taking anything off: the first order finishes on tick 2.
    private const int TicksBeforeAnOrderFinishes = OrdersModule.TicksAnOrderTakes;

    // The orders of the first two ticks, by the entity ID each was handed: slots 0 to 5, each new, so each
    // ID carries reuse counter 1. Widgets go up by one within a tick (Workbench), so no two orders are the
    // same value, and each order carries the tick it was placed on.
    private static readonly EntityId[] FirstOrderIds =
        [.. new[] { "0#1", "1#1", "2#1", "3#1", "4#1", "5#1" }.Select(EntityId.Parse)];

    private static readonly Order[] FirstOrders =
        [new(1, 0), new(2, 0), new(3, 0), new(2, 1), new(3, 1), new(4, 1)];

    // Tick 2 takes the three orders of tick 0 off slots 0, 1 and 2 and places three more. The world applies
    // a tick's removals in ascending entity ID order whatever order they were recorded in
    // (work/m1-entities/progress.md, T5), so slot 2 is freed last and the allocator, which hands out the most
    // recently freed slot first, gives it to the first order placed. The mod records its removals in
    // descending order, so applying them as recorded would put the first order on slot 0 instead.
    private static readonly EntityId[] ReusedSlotsInPlacingOrder =
        [.. new[] { "2#3", "1#3", "0#3" }.Select(EntityId.Parse)];

    private static readonly Order[] OrdersOfTheThirdTick = [new(3, 2), new(4, 2), new(5, 2)];

    [Test]
    public void World_OfTheModsWorkbench_HoldsTheOrdersItPlaced_UnderTheEntityIdsTheWorldHandedThem()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOfTheWorkbench(metrics);

        Advance(world, TicksBeforeAnOrderFinishes);

        Assert.That(world.Entities.LiveCount, Is.EqualTo(OnTheBench));
        Assert.That(OrdersOf(world, FirstOrderIds), Is.EqualTo(FirstOrders));
    }

    [Test]
    public void World_OfTheModsWorkbench_WhenItsOrdersFinish_PlacesTheNewOnesOnTheSlotsItFreedInAscendingOrder()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOfTheWorkbench(metrics);
        Advance(world, TicksBeforeAnOrderFinishes);

        world.Advance();

        // The finished orders' IDs are dead for good, the bench holds what it held, and the orders of the
        // tick sit on the freed slots in the order the world applied the removals in.
        Assert.That(FirstOrderIds[..OrdersModule.OrdersPerTick].Select(world.Entities.IsAlive), Has.None.True);
        Assert.That(world.Entities.LiveCount, Is.EqualTo(OnTheBench));
        Assert.That(OrdersOf(world, ReusedSlotsInPlacingOrder), Is.EqualTo(OrdersOfTheThirdTick));
    }

    [Test]
    public void World_OfTheModsWorkbench_RecordsTheModsComponentInItsHashTrailUnderItsIdAtEveryTick()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOfTheWorkbench(metrics);

        Advance(world, TicksBeforeAnOrderFinishes + 1);

        Assert.That(
            OrdersInTheTrailOf(world).Select(entry => entry.Tick),
            Is.EqualTo(Enumerable.Range(0, TicksBeforeAnOrderFinishes + 1)));
    }

    [Test]
    public void Advance_OfAWorldWithTheModsWorkbench_AfterWarmUp_AllocatesNothing()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOfTheWorkbench(metrics);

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

    // The orders the world holds against the given entity IDs, read between two ticks as a host reads.
    private static Order[] OrdersOf(World world, IEnumerable<EntityId> entities)
    {
        var orders = (Component<Order>)world.GetStore(OrdersModule.OrderId);
        return [.. entities.Select(entity => orders.Read(entity))];
    }

    // The trail's entries for the mod's component, oldest tick first: the order the trail is read in.
    private static HashTrailEntry[] OrdersInTheTrailOf(World world) =>
        [.. Enumerable.Range(0, world.HashTrail.Count)
            .Select(index => world.HashTrail[index])
            .Where(entry => entry.Store == OrdersModule.OrderId)];

    // A world of the mod's module alone, built the way any host builds one and checking store access as
    // every world does unless its host says not to: the mod's system is held to what it declared.
    private static World WorldOfTheWorkbench(MetricSampler metrics)
    {
        var time = TimeProvider.System;
        return new WorldBuilder([new OrdersModule()])
        {
            Seed = new WorldSeed(11),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),
            // No system of this world splits its work: a scheduler of the calling thread alone makes no
            // thread, so nothing is left to dispose.
            Jobs = new JobScheduler(threadCount: 1),
            ChunkSize = 1,
            MaximumLiveEntityIds = OnTheBench,
            StartingEntityRows = OnTheBench,
            StartingEntityCommands = OrdersModule.OrdersPerTick,
            TimedTickCapacity = 8,
        }.Build();
    }
}
