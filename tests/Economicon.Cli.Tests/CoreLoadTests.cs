// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>core-load</c> world at a size a fast test can run: the entities it holds, the churn that keeps it
/// that size, the ten systems that visit every entity in parallel chunks, and the table store its field pass
/// writes and folds in chunk order.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class CoreLoadTests
{
    // The size these tests run. What a tick visits, spawns, removes and folds is the same shape at any size,
    // so a thousand entities prove it and a Debug build's tick costs microseconds; the scenario's own
    // 100,000 are pinned by CoreLoadShapeTests.
    private const int Entities = 1_000;
    private const int ChurnPerTick = 40;
    private const int FieldRows = 256;

    // Four chunks of the field pass and sixteen of a visit: enough that a chunk folded out of place is
    // another number and that eight threads each get chunks.
    private const int ChunkSize = 64;

    // Enough ticks that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 2;
    private const int MeasuredTicks = 4;

    private static readonly NamespacedId EntityIds = new(NoEntities.StoreId);

    private static CoreLoadModule TheModule() => new(Entities, ChurnPerTick, FieldRows);

    [Test]
    public void Advance_TheLoadsFillTicks_FillTheWorldWithTheEntitiesItChurns()
    {
        using var host = new CoreLoadWorld(TheModule(), threads: 1, ChunkSize);

        var world = host.Filled();

        Assert.That(world.Entities.LiveCount, Is.EqualTo(Entities));
    }

    [Test]
    public void Advance_ATickAfterTheFill_ChurnsTheEntityIds_AndLeavesTheWorldTheSizeItChurnsAt()
    {
        using var host = new CoreLoadWorld(TheModule(), threads: 1, ChunkSize);
        var world = host.Filled();
        var beforeTheChurn = LatestHashOf(world, EntityIds);

        world.Advance();

        // The world holds what it held, so the tick removed as many entities as it spawned, and the IDs it
        // holds are not the IDs it held: a tick that removed none, or spawned none, moves one or the other.
        Assert.That(world.Entities.LiveCount, Is.EqualTo(Entities));
        Assert.That(LatestHashOf(world, EntityIds), Is.Not.EqualTo(beforeTheChurn));
    }

    [Test]
    public void CoreLoadModule_WithEntitiesThatDoNotSpreadOverItsArchetypes_FailsNamingTheNumbers()
    {
        var failure = Assert.Throws<ArgumentException>(() => new CoreLoadModule(1_002, ChurnPerTick, FieldRows));

        Assert.That(failure.Message, Does.Contain("1002 entities churning 40"));
    }

    [Test]
    public void CoreLoadModule_WithAFieldStoreOfNoRows_Fails()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CoreLoadModule(Entities, ChurnPerTick, fieldRows: 0));
    }

    [TestCase(1)]
    [TestCase(8)]
    public void Advance_AfterWarmUp_AllocatesNothingOnTheTicksOwnThread(int threads)
    {
        using var host = new CoreLoadWorld(TheModule(), threads, ChunkSize);
        var world = host.Filled();

        // The tick's own thread: what a worker allocates is held to zero by the scheduler's own allocation
        // tests (tests/Economicon.Core.Tests/Jobs), which read every thread's count.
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
}
