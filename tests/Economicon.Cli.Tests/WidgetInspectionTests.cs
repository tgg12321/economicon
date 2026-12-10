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
/// What the stand-in mod does with the engine's job scheduler (testmods/TestMod, InspectionModule): a system
/// of its own that runs an ordered reduction with a combine of its own and chunk streams keyed by its own
/// system ID, on the scheduler and with the chunk size the context of its world hands it, and writes the
/// result to a store of its own, which the world hashes into its trail. All of it through the public API of
/// Economicon.Core and Economicon.Sim alone, as a mod reaches them.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class WidgetInspectionTests
{
    // 40 benches of widgets, the last one the 16 left over. A bench is a chunk: its size is the world's.
    private const int Widgets = 10_000;
    private const int WidgetsPerBench = 256;

    // The mod's own numbers, restated here: the reference below is written from what the mod says it does
    // and not read off its loop.
    private const long Grades = 100;
    private const long RejectedBelow = 7;
    private const int TallyTurn = 5;

    private const int Ticks = 20;

    private static readonly WorldSeed Seed = new(1);

    // A system the engine itself declares, named as the engine's jobs-load scenario names its own
    // (JobsLoad): what the mod's draws are compared against.
    private static readonly NamespacedId AnEngineSystem = new("engine:jobs-load");

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 2;
    private const int MeasuredTicks = 5;

    [Test]
    public void System_TheSystemTheModDrawsUnder_IsAnIdInTheModsOwnPack()
    {
        Assert.That(InspectionModule.System.ToString(), Is.EqualTo("testmod:inspection"));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    public void Advance_OfAWorldWithTheModsInspection_OnAnyNumberOfThreads_LeavesTheTallyOneThreadStampsBenchByBench(
        int threadCount)
    {
        using var jobs = new JobScheduler(threadCount);
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(jobs, metrics, new InspectionModule(Widgets));

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(TallyIn(world), Is.EqualTo(TallyStampedByOneThread(InspectionModule.System, tick: 0)));

            // The mod's draws are its own: the same world, benches and tick under an engine system's ID
            // reject other widgets, so adding the mod changes no engine system's draws.
            Assert.That(TallyIn(world), Is.Not.EqualTo(TallyStampedByOneThread(AnEngineSystem, tick: 0)));
        });
    }

    [Test]
    public void Advance_ASecondTick_DrawsThatTicksOwnNumbersAndNotTheFirstsAgain()
    {
        using var jobs = new JobScheduler(threadCount: 2);
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(jobs, metrics, new InspectionModule(Widgets));
        world.Advance();
        var first = TallyIn(world);

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(TallyIn(world), Is.EqualTo(TallyStampedByOneThread(InspectionModule.System, tick: 1)));
            Assert.That(TallyIn(world), Is.Not.EqualTo(first));
        });
    }

    // The mod's result is in the world's hash trail: at every tick the trail holds, for the mod's store, the
    // hash of a table holding that tick's tally, on one thread and on eight.
    [TestCase(1)]
    [TestCase(8)]
    public void Advance_OfAWorldWithTheModsInspection_RecordsEachTicksTallyInTheHashTrail(int threadCount)
    {
        using var jobs = new JobScheduler(threadCount);
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(jobs, metrics, new InspectionModule(Widgets));

        Advance(world, Ticks);

        var expected = Enumerable.Range(0, Ticks).Select(tick => new HashTrailEntry(
            tick, InspectionModule.Tally, HashOfATableHolding(TallyStampedByOneThread(InspectionModule.System, tick))));
        Assert.That(TrailOf(world), Is.EqualTo(expected));
    }

    // A mod that asks for something no inspection can be fails the load of its world, and the world says
    // which module it was.
    [Test]
    public void Build_OfAWorldWithAnInspectionOfNoWidgets_FailsTheLoadNamingTheModsModule()
    {
        using var jobs = new JobScheduler(threadCount: 1);
        using var metrics = new MetricSampler(capacity: 1);
        var module = new InspectionModule(widgets: 0);

        var failure = Assert.Throws<WorldLoadException>(() => WorldOf(jobs, metrics, module));

        Assert.That(failure.Message, Does.Contain($"'{module.Id}'").And.Contain("widgets"));
    }

    // On one thread the caller's count is every byte the tick allocated; what the scheduler does on its
    // workers is the engine's own test (JobSchedulerAllocationTests).
    [Test]
    public void Advance_OfAWorldWithTheModsInspection_AfterWarmUp_AllocatesNothing()
    {
        using var jobs = new JobScheduler(threadCount: 1);
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(jobs, metrics, new InspectionModule(Widgets));

        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // The tally of the last of the seven ticks: proof the measured ticks really ran.
        Assert.That(
            TallyIn(world),
            Is.EqualTo(TallyStampedByOneThread(InspectionModule.System, tick: WarmUpTicks + MeasuredTicks - 1)));
    }

    // The tally one thread stamps by hand, with no scheduler and no world: each bench counts the widgets its
    // own stream grades below the mark, and the tally so far is turned before the bench's count is stamped
    // into it, so the place of every bench is part of the answer.
    private static long TallyStampedByOneThread(NamespacedId system, long tick)
    {
        var tally = 0L;
        for (int bench = 0, first = 0; first < Widgets; bench++, first += WidgetsPerBench)
        {
            var grades = RandomSource.ForChunk(Seed, system, bench, tick);
            var rejected = 0L;
            for (var widget = first; widget < int.Min(Widgets, first + WidgetsPerBench); widget++)
            {
                rejected += grades.NextLong(0, Grades) < RejectedBelow ? 1 : 0;
            }

            tally = long.RotateLeft(tally, TallyTurn) ^ rejected;
        }

        return tally;
    }

    private static long TallyIn(World world) =>
        ((TableStore)world.GetStore(InspectionModule.Tally)).Read<long>(InspectionModule.TallyColumn)[0];

    // Of a table built for the comparison, so no hash is copied into the test from the code it tests.
    private static ulong HashOfATableHolding(long tally)
    {
        var table = new TableStore(new NamespacedId("x:fresh"), rowCount: 1, typeof(long));
        table.Write<long>(InspectionModule.TallyColumn)[0] = tally;
        return table.Hash();
    }

    // The trail's entries for the mod's store, oldest tick first; the world's own store of its entity IDs is
    // in the trail too, and is not the mod's result.
    private static HashTrailEntry[] TrailOf(World world) =>
        [.. Enumerable.Range(0, world.HashTrail.Count)
            .Select(index => world.HashTrail[index])
            .Where(entry => entry.Store == InspectionModule.Tally)];

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    // A world of the mod's module alone, built the way any host builds one: the scheduler and the bench size
    // are the host's to hand in, and reach the mod's system through its context.
    private static World WorldOf(JobScheduler jobs, MetricSampler metrics, InspectionModule inspection)
    {
        var time = TimeProvider.System;
        return new WorldBuilder([inspection])
        {
            Seed = Seed,
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),
            Jobs = jobs,
            ChunkSize = WidgetsPerBench,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
        }.Build();
    }
}
