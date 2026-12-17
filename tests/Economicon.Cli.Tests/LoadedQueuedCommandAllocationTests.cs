// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a tick and an autosave's pooled copy cost once a load has handed a session far more commands than it
/// held before: the buffers a copy keeps for the queued commands are sized for the game that was running, and
/// a host keeps its pooled copies across a load
/// (work/m2-saves/goal.md, Scope; work/m2-snapshots/progress.md, T9's follow-up).
/// </summary>
/// <remarks>
/// The bug this catches is a copy or a tick that pays for that growth over and over: growing a buffer once is
/// a load's own cost, but a tick of a game that has loaded must not allocate, and a buffer re-grown or
/// re-taken on every autosave would be a hitch each time the save interval comes round.
/// </remarks>
// Allocation is counted exactly only where no other fixture runs beside this one.
[NonParallelizable]
public class LoadedQueuedCommandAllocationTests
{
    // Far more orders than turn-order's own six-tick script submits, and well inside a turn's byte limit.
    private const int ManyOrders = 400;

    // Where both runs stand when the save is taken, long enough in for the world's own buffers to have grown.
    private const int SavedAt = 20;

    // One cycle of the scenario's script, so every tick it scripts runs again after the load.
    private const int TicksAfterTheLoad = 6;

    [Test]
    public void Advance_AfterALoadThatHandsItManyCommands_AllocatesNothingPerTickOrPooledCopy()
    {
        var file = ScenarioFile.ReadFrom(ScenarioSessionContinuationTests.PathOf("turn-order"));
        using var busy = ScenarioSessionRun.Of(file, ModuleCatalog.OfTheEngine, threads: 1, hashTickCapacity: 2);
        busy.AdvanceTo(SavedAt);
        busy.SubmitTheFirstOrderOver(ManyOrders);
        busy.AdvanceTo(SavedAt + 1);
        var saved = busy.StateToSave();

        using var loaded = ScenarioSessionRun.Of(file, ModuleCatalog.OfTheEngine, threads: 1, hashTickCapacity: 2);
        loaded.AdvanceTo(SavedAt + 1);
        var pooled = WorldSnapshot.Of(loaded.World);     // the copy a host would already hold when the load comes
        var ticks = new long[TicksAfterTheLoad];
        var takes = new long[TicksAfterTheLoad];

        // Measured by hand rather than through Allocation.Measure: the first tick and the first copy after the
        // load are the ones this watches, and warm-up runs would spend them before the count started.
        var restoring = GC.GetAllocatedBytesForCurrentThread();
        loaded.RestoreFrom(saved);
        var restored = GC.GetAllocatedBytesForCurrentThread() - restoring;
        for (var after = 0; after < TicksAfterTheLoad; after++)
        {
            var ticking = GC.GetAllocatedBytesForCurrentThread();
            loaded.AdvanceTo(loaded.World.Tick + 1);
            ticks[after] = GC.GetAllocatedBytesForCurrentThread() - ticking;
            var taking = GC.GetAllocatedBytesForCurrentThread();
            pooled.TakeAgain();
            takes[after] = GC.GetAllocatedBytesForCurrentThread() - taking;
        }

        TestContext.Out.WriteLine(
            $"{saved.Session!.CommandCount} commands held, {saved.Snapshot.QueuedCommandCount} queued; "
            + $"the restore cost {restored} B");
        Assert.Multiple(() =>
        {
            Assert.That(
                saved.Session!.CommandCount,
                Is.GreaterThanOrEqualTo(ManyOrders),
                "the commands the save handed the load");
            Assert.That(ticks, Is.All.Zero, "bytes a tick allocated after the load");
            Assert.That(takes, Is.All.Zero, "bytes a pooled copy allocated after the load");
        });
    }
}
