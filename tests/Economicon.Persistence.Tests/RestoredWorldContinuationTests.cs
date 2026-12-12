// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A world restored from a snapshot carries on as the run it was taken from did: given the same commands, it
/// gives the same hash trail for every tick after the snapshot, whatever the number of worker threads on
/// either side of the save (work/m2-snapshots/goal.md, "Restore and carrying on without a session").
/// </summary>
public class RestoredWorldContinuationTests
{
    /// <summary>The tick the snapshot is taken at, and the tick both runs end at, as goal.md words it.</summary>
    private const int SavedAt = 300;
    private const int RunTo = 600;

    /// <summary>
    /// The same check over a thirtieth of those ticks, for the fast tier. One run of the world below is
    /// 10,000 sim events and its tick's orders a tick, and two runs of it on eight worker threads each, so
    /// the ticks have to be few: at thirty and sixty this case took 1.2 s when it ran first and paid the
    /// assembly's own warm-up, over the second a fast test may take, and the owner's PC is busy while
    /// agents work (docs/agents/workflow.md). Ten ticks before the snapshot and ten after catch a restore
    /// that does not carry on as its run did just as thirty and thirty do; the span above is kept, with
    /// every thread count, in the slow tier, which CI runs at every push.
    /// </summary>
    private const int FastSavedAt = 10;
    private const int FastRunTo = 20;

    /// <summary>
    /// The orders one tick of the fast-sized world is given, from two player slots, every tenth of them an
    /// order of nothing the action refuses (<see cref="CommandLoadModule.OrderOf"/>). The scenario's own
    /// thousand a tick are the slow-tier run below.
    /// </summary>
    private const int OrdersPerTick = 4;

    [TestCase(1, 1)]
    [TestCase(8, 8)]
    [TestCase(1, 8)]
    [TestCase(8, 1)]
    public void Advance_AfterARestoreMidRun_GivesTheSameHashTrailAsTheRunItWasTakenFrom(
        int threadsWhenSaved, int threadsWhenLoaded) =>
        TheSameTrailAfterARestore(threadsWhenSaved, threadsWhenLoaded, FastSavedAt, FastRunTo);

    // goal.md's own span: taken at tick 300 and run to 600, with 1 and with 8 worker threads in both
    // directions. It is the same check as the fast-tier one above over ten times the ticks.
    [TestCase(1, 1)]
    [TestCase(8, 8)]
    [TestCase(1, 8)]
    [TestCase(8, 1)]
    [Category("Slow")]
    public void Advance_AfterARestoreAtTick300_GivesTheSameHashTrailAsTheUninterruptedRunTo600(
        int threadsWhenSaved, int threadsWhenLoaded) =>
        TheSameTrailAfterARestore(threadsWhenSaved, threadsWhenLoaded, SavedAt, RunTo);

    // The commands a world has already received for later ticks are state a snapshot keeps, so a loaded
    // world applies them at their own ticks without the host submitting them again. The bug this catches is
    // a restore that drops them: the two runs then differ from the first tick the dropped commands targeted.
    [Test]
    public void Advance_AfterARestoreOfASnapshotWithCommandsAlreadyQueued_AppliesThemAtTheirOwnTicks() =>
        TheSameTrailAfterARestoreWithCommandsAlreadyQueued(FastSavedAt, FastRunTo);

    // goal.md's own case: the snapshot is taken while the commands for tick 301 and later are queued.
    [Test]
    [Category("Slow")]
    public void Advance_AfterARestoreOfASnapshotWithTick301sCommandsQueued_AppliesThemAtTheirOwnTicks() =>
        TheSameTrailAfterARestoreWithCommandsAlreadyQueued(SavedAt, RunTo);

    // The same check on the world econ bench runs: core-load's hundred thousand churning entities beside the
    // command module's thousand orders and ten thousand events a tick, on the eight worker threads the
    // scenario uses. It is what shows the restore carries the entity tables, the ID allocator and the
    // components of a world of real size, which the small world above has only a few rows of.
    [Test]
    [Category("Slow")]
    public void Advance_AfterARestoreMidRunOfTheFullSizedWorld_GivesTheSameHashTrailAsTheRunItWasTakenFrom()
    {
        var type = CommandLoadModule.OrderId;
        var filled = new CoreLoadModule().FillTicks;
        using var saving = new FullSizeCommandLoadHost(threads: 8, hashTickCapacity: filled + RunTo + 1);
        var saved = saving.BuildAndFill();
        AdvanceWithItsOrders(saved, type, until: filled + SavedAt, CommandLoadModule.OrdersPerTick);
        var snapshot = WorldSnapshot.Of(saved);
        AdvanceWithItsOrders(saved, type, until: filled + RunTo, CommandLoadModule.OrdersPerTick);
        using var loading = new FullSizeCommandLoadHost(threads: 8, hashTickCapacity: filled + RunTo + 1);
        var loaded = loading.BuildAndFill();

        snapshot.RestoreInto(loaded);
        AdvanceWithItsOrders(loaded, type, until: filled + RunTo, CommandLoadModule.OrdersPerTick);

        Assert.Multiple(() =>
        {
            Assert.That(TrailFrom(loaded, filled + SavedAt), Is.EqualTo(TrailFrom(saved, filled + SavedAt)));
            Assert.That(loaded.FinalStateHash(), Is.EqualTo(saved.FinalStateHash()));
        });
    }

    private static void TheSameTrailAfterARestore(
        int threadsWhenSaved, int threadsWhenLoaded, long savedAt, long runTo)
    {
        var type = CommandLoadModule.OrderId;
        using var saving = ACommandLoadHost(threadsWhenSaved);
        var orders = new CommandLoadModule();
        var saved = saving.Build(orders);
        AdvanceWithItsOrders(saved, type, until: savedAt);
        var snapshot = WorldSnapshot.Of(saved);
        AdvanceWithItsOrders(saved, type, until: runTo);
        using var loading = ACommandLoadHost(threadsWhenLoaded);
        var loaded = loading.Build(new CommandLoadModule());

        snapshot.RestoreInto(loaded);
        AdvanceWithItsOrders(loaded, type, until: runTo);

        Assert.Multiple(() =>
        {
            Assert.That(TrailFrom(loaded, savedAt), Is.EqualTo(TrailFrom(saved, savedAt)));
            Assert.That(loaded.FinalStateHash(), Is.EqualTo(saved.FinalStateHash()));

            // The run really applied commands from both player slots and the action really refused some of
            // them: a run whose commands all fell away would compare two worlds nothing changed.
            Assert.That(orders.CommandsApplied, Is.GreaterThan(0), "commands applied");
            Assert.That(orders.CommandsRejected, Is.GreaterThan(0), "commands rejected");
        });
    }

    private static void TheSameTrailAfterARestoreWithCommandsAlreadyQueued(long savedAt, long runTo)
    {
        var type = CommandLoadModule.OrderId;
        using var saving = ACommandLoadHost(threads: 1);
        var saved = saving.Build(new CommandLoadModule());
        AdvanceWithItsOrders(saved, type, until: savedAt);
        SubmitTheOrdersOf(saved, type, savedAt);
        SubmitTheOrdersOf(saved, type, savedAt + 1);
        var snapshot = WorldSnapshot.Of(saved);
        AdvanceWithItsOrders(saved, type, until: runTo);
        using var loading = ACommandLoadHost(threads: 1);
        var loaded = loading.Build(new CommandLoadModule());

        snapshot.RestoreInto(loaded);
        loaded.Advance();
        loaded.Advance();
        AdvanceWithItsOrders(loaded, type, until: runTo);

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.QueuedCommandCount, Is.EqualTo(2 * OrdersPerTick), "queued at the snapshot");
            Assert.That(TrailFrom(loaded, savedAt), Is.EqualTo(TrailFrom(saved, savedAt)));
        });
    }

    private static SnapshotHost ACommandLoadHost(int threads) =>
        new(threads, hashTickCapacity: RunTo + 1, eventCapacity: CommandLoadModule.EventsPerTick);

    // One tick of the world: the host submits the tick's orders, which is the only way into a world, and
    // then the tick that applies them runs.
    private static void AdvanceWithItsOrders(
        World world, NamespacedId type, long until, int ordersPerTick = OrdersPerTick)
    {
        while (world.Tick < until)
        {
            if (world.QueuedCommandCount == 0)
            {
                SubmitTheOrdersOf(world, type, world.Tick, ordersPerTick);
            }

            world.Advance();
        }
    }

    private static void SubmitTheOrdersOf(
        World world, NamespacedId type, long tick, int ordersPerTick = OrdersPerTick)
    {
        for (var at = 0; at < ordersPerTick; at++)
        {
            var sequence = (tick * ordersPerTick) + at;
            world.Submit(
                type,
                playerSlot: at % 2,
                tick,
                sequence,
                CommandLoadModule.OrderOf((int)sequence),
                CommandLoadOrder.Write);
        }
    }

    // Every store's hash at every hash tick from <paramref name="tick"/> on, in the trail's own order.
    private static string[] TrailFrom(World world, long tick)
    {
        var entries = new List<string>();
        for (var at = 0; at < world.HashTrail.Count; at++)
        {
            var entry = world.HashTrail[at];
            if (entry.Tick >= tick)
            {
                entries.Add(string.Create(
                    CultureInfo.InvariantCulture, $"tick {entry.Tick} {entry.Store} {entry.Hash:X16}"));
            }
        }

        return [.. entries];
    }
}
