// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;
using TestMod.Presentation;

namespace Economicon.Cli.Tests;

/// <summary>
/// The whole way through for a mod (work/m4-publication/goal.md, "A mod can use it"): testmods/TestMod
/// registers a publication of its own grid store with the tick before's values, through the public API
/// alone, and testmods/TestMod.Presentation - which sets no sim tier and which no engine file names -
/// subscribes to it by ID and reads the warmth as floats on a thread of its own.
/// </summary>
public class TestModPublicationTests
{
    private const int Buffers = PublicationHandover<FloorCell>.MinimumBufferCount;
    private const int Cells = FloorModule.Width * FloorModule.Height;

    // The stove's own cell, which gains the most each tick, so what it reports says the warmth moved.
    private const int Stove = (1 * FloorModule.Width) + 5;

    // The first tick with a tick before it to blend from, which is the one the watcher waits for.
    private const long BlendableTick = 1;

    // Far above that tick: a reader the machine holds off is still handed one long before this, and a
    // failure is then a failed assertion rather than a world that advances for ever.
    private const int TickCap = 100_000;

    [Test]
    public void FloorView_OnItsOwnThread_ReadsTheWarmthTheModsSystemWroteAndTheTickBefores()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics);
        var view = new FloorView(Buffers);
        view.Subscribe(world);
        using var watcher = FloorWatcher.Watching(view, BlendableTick);

        for (var tick = 0; tick < TickCap && !watcher.Took; tick++)
        {
            world.Advance();
        }

        watcher.Stop();
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"The mod's own thread {watcher.ReadOnThread} read tick {watcher.Tick} beside tick {watcher.PreviousTick},"));
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"the stove's cell at {watcher.Warmth[Stove]} and {watcher.Previous[Stove]} before it, while the world"));
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"advanced on thread {Environment.CurrentManagedThreadId}."));
        Assert.Multiple(() =>
        {
            Assert.That(watcher.ReadOnThread, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(watcher.Tick, Is.GreaterThanOrEqualTo(BlendableTick));
            Assert.That(watcher.PreviousTick, Is.EqualTo(watcher.Tick - 1));

            // A tick's heating runs before the publish step of the same tick, so the publication of tick t
            // carries the warmth after t + 1 ticks of it.
            Assert.That(watcher.Warmth, Is.EqualTo(WarmthAfter(watcher.Tick + 1)));
            Assert.That(watcher.Previous, Is.EqualTo(WarmthAfter(watcher.Tick)));
            Assert.That(world.CopyCountOf(FloorModule.WarmthView), Is.GreaterThan(0));
            Assert.That(view.Handover.SimWaits, Is.Zero);
            Assert.That(view.Handover.ReaderWaits, Is.Zero);
        });
    }

    [Test]
    public void Subscribe_AViewOfTheModsFloor_IsTheOnlyPublicationTheWorldHas()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics);

        Assert.That(world.PublicationCount, Is.EqualTo(1));
        Assert.That(world.GetPublication(0), Is.EqualTo(FloorModule.WarmthView));
    }

    [Test]
    public void Write_AColumnOfFixed64Values_IsRefusedBecauseTheModsFloorPublishesWholeNumbers()
    {
        var view = new FloorView(Buffers);
        var cells = new FloorCell[Cells];

        var refused = Assert.Throws<NotSupportedException>(
            () => view.Write(FloorModule.WarmthColumn, [Fixed64.One], cells));

        Assert.That(refused.Message, Does.Contain("whole numbers"));
    }

    // The mod's warmth after that many ticks, in the floats its presentation side holds: the mod's own
    // public arithmetic, which is where the expected values come from and not from the publication.
    private static float[] WarmthAfter(long ticks)
    {
        var warmth = FloorModule.WarmthAfter(ticks);
        var cells = new float[warmth.Length];
        for (var cell = 0; cell < warmth.Length; cell++)
        {
            cells[cell] = warmth[cell];
        }

        return cells;
    }

    // A world of the mod's floor alone, built the way any host builds one.
    private static World WorldOf(MetricSampler metrics)
    {
        var time = TimeProvider.System;
        return new WorldBuilder([new FloorModule()])
        {
            Seed = new WorldSeed(7),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),
            Jobs = new JobScheduler(threadCount: 1),
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
        }.Build();
    }
}
