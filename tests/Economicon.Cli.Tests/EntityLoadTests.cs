// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>entity-load</c> scenario's tick at a size a fast test can run: one system that updates a component
/// of every entity, and one that removes and spawns entities through the world's command buffer, in a world
/// whose every store is hashed every tick.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class EntityLoadTests
{
    // The size these tests run. What a tick spawns, removes, updates and allocates is the same shape at any
    // size, so a thousand entities prove it and a Debug build's tick costs microseconds; the scenario's own
    // 100,000 are pinned by EngineSuiteTests.
    private const int Entities = 1_000;
    private const int ChurnPerTick = 40;

    // Enough ticks that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 2;
    private const int MeasuredTicks = 4;

    // What the world of Entities entities holds after its fill ticks and ChurnedTicks churned ticks, read
    // from the run and the same on every machine: every component's bytes and the entity IDs' are a fixed
    // form (work/m1-entities/progress.md, T6), so CI holds Windows, Linux and macOS ARM64 to this number. A
    // tick that spawned, removed or updated anything else reaches another one.
    private const int ChurnedTicks = 3;
    private const ulong HashOfTheChurnedWorld = 0xE1C471D0D68F15D8;

    // The world's own store of its entity IDs: what the allocator's state hashes to (progress.md, T6).
    private static readonly NamespacedId EntityIds = new(NoEntities.StoreId);

    [Test]
    public void Advance_TheLoadsFillTicks_FillTheWorldWithTheEntitiesItChurns()
    {
        var module = new EntityLoadModule(Entities, ChurnPerTick);
        using var metrics = new MetricSampler(capacity: 4);

        var world = TheFilledWorld(module, metrics);

        Assert.That(world.Entities.LiveCount, Is.EqualTo(Entities));
    }

    [Test]
    public void Advance_ATickAfterTheFill_ChurnsTheEntityIds_AndLeavesTheWorldTheSizeItChurnsAt()
    {
        var module = new EntityLoadModule(Entities, ChurnPerTick);
        using var metrics = new MetricSampler(capacity: 4);
        var world = TheFilledWorld(module, metrics);
        var beforeTheChurn = LatestHashOf(world, EntityIds);

        world.Advance();

        // The world holds what it held, so the tick removed as many entities as it spawned, and the IDs it
        // holds are not the IDs it held: a tick that removed none, or spawned none, moves one or the other.
        Assert.That(world.Entities.LiveCount, Is.EqualTo(Entities));
        Assert.That(LatestHashOf(world, EntityIds), Is.Not.EqualTo(beforeTheChurn));
    }

    [Test]
    public void Advance_TheFillAndThreeChurnedTicks_LeaveTheWorldAtOneHashOnEveryMachine()
    {
        var module = new EntityLoadModule(Entities, ChurnPerTick);
        using var metrics = new MetricSampler(capacity: 4);
        var world = TheChurnedWorld(module, metrics);

        var hash = world.FinalStateHash();

        Assert.That(hash, Is.EqualTo(HashOfTheChurnedWorld));
    }

    [Test]
    public void EntityLoadModule_WithEntitiesThatDoNotSpreadOverItsArchetypes_FailsNamingTheNumbers()
    {
        var failure = Assert.Throws<ArgumentException>(() => new EntityLoadModule(1_002, ChurnPerTick));

        Assert.That(failure.Message, Does.Contain("1002 entities churning 40"));
    }

    [Test]
    public void EntityLoadModule_RemovingMoreRowsThanATablesLowestTenthHolds_FailsNamingTheRows()
    {
        var failure = Assert.Throws<ArgumentException>(() => new EntityLoadModule(40, ChurnPerTick));

        Assert.That(failure.Message, Does.Contain("cannot remove 5 rows a tick").And.Contains("holds 1 rows"));
    }

    [Test]
    public void Advance_AfterWarmUp_AllocatesNothing()
    {
        var module = new EntityLoadModule(Entities, ChurnPerTick);
        using var metrics = new MetricSampler(capacity: 4);
        var world = TheChurnedWorld(module, metrics, timedTicks: MeasuredTicks);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());

        Assert.That(allocated, Is.Zero);
        Assert.That(world.Entities.LiveCount, Is.EqualTo(Entities));
    }

    // The latest hash the world took of one of its stores, which it takes at the end of every tick.
    private static ulong LatestHashOf(World world, NamespacedId store)
    {
        var trail = world.HashTrail;
        for (var entry = trail.Count - 1; entry >= 0; entry--)
        {
            if (trail[entry].Store == store)
            {
                return trail[entry].Hash;
            }
        }

        throw new InvalidOperationException($"The world has taken no hash of store '{store}'.");
    }

    // A world of the load alone, built as the benchmark suite builds the scenario's: its tables start at the
    // rows they hold, its command buffer at the commands a tick records, and its stores are hashed every
    // tick. The store access check is the world builder's default here, which is on, unlike the suite's.
    private static World TheWorld(EntityLoadModule module, MetricSampler metrics, int timedTicks = 1) =>
        new WorldBuilder([module])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 4),
            // No system of this world splits its work: a scheduler of the calling thread alone makes no
            // thread, so nothing is left to dispose.
            Jobs = new JobScheduler(threadCount: 1),
            ChunkSize = 1,
            MaximumLiveEntityIds = module.Entities,
            StartingEntityRows = module.EntitiesPerArchetype,
            StartingEntityCommands = module.ChurnPerTick,
            TimedTickCapacity = timedTicks,
        }.Build();

    // The world after its fill ticks: the first tick of a measured pass starts here.
    private static World TheFilledWorld(EntityLoadModule module, MetricSampler metrics, int timedTicks = 1)
    {
        var world = TheWorld(module, metrics, timedTicks);
        for (var fill = 0; fill < module.FillTicks; fill++)
        {
            world.Advance();
        }

        return world;
    }

    // The world after its fill ticks and ChurnedTicks ticks of churn: the steady state the scenario measures.
    private static World TheChurnedWorld(EntityLoadModule module, MetricSampler metrics, int timedTicks = 1)
    {
        var world = TheFilledWorld(module, metrics, timedTicks);
        for (var churned = 0; churned < ChurnedTicks; churned++)
        {
            world.Advance();
        }

        return world;
    }
}
