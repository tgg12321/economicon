// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A loaded game carries on playing: the engine's multi-slot scenario is run to a tick, its world and its
/// session are handed to a fresh world as a snapshot and as save bytes, and both carry on to the end with the
/// same scripted orders. What the run leaves after the load has to be what the uninterrupted run left over
/// the same ticks, whichever worker thread count the save was taken with and whichever it was loaded with
/// (work/m2-saves/goal.md, Continuing a loaded world).
/// </summary>
/// <remarks>
/// The bug these catch is state outside the stores that a save does not carry: a session's sequence numbers,
/// the turn it has gathered up to, the orders it already holds for ticks to come, or the commands a world has
/// queued for them. Any of those lost, and the ticks after the load apply other orders than the run they were
/// taken from, which the trail shows at the first tick that differs.
/// </remarks>
public class ScenarioSessionContinuationTests
{
    // The engine's four-slot scenario, whose orders do not commute: a mark applied in another order leaves
    // another trail.
    private const string TheMultiSlotScenario = "turn-order";

    // The tick the save is taken at and the tick both runs end on, as the goal names them.
    private const int SavedAt = 300;
    private const int RunTo = 600;

    // What a run submits in the tick before the save over the orders its own script holds: none, or a busy
    // game's worth, all of them for a tick the world has not run when the save is taken.
    private const int NoOrdersBeyondTheScript = 0;
    private const int OrdersForTheTickAfterTheSave = 400;

    /// <summary>
    /// The full span the goal names: three hundred ticks before the save and three hundred after it. Four
    /// runs of six hundred ticks of this world cost 33 ms a case, so it stays in the fast tier.
    /// </summary>
    [TestCase(1, 1)]
    [TestCase(8, 8)]
    [TestCase(1, 8)]
    [TestCase(8, 1)]
    public void Advance_AfterALoadAtTick300_GivesTheSameHashTrailAsTheUninterruptedRunTo600(
        int savedWith, int loadedWith) =>
        TheSameTrailAfterALoad(
            PathOf(TheMultiSlotScenario),
            ModuleCatalog.OfTheEngine,
            savedWith,
            loadedWith,
            SavedAt,
            RunTo,
            NoOrdersBeyondTheScript);

    /// <summary>
    /// The case the goal names beside the thread counts: the save is taken while the session already holds
    /// orders for a tick the world has not run, which here is the first tick after the save (the trail numbers
    /// its result 301). Four hundred of the scenario's own orders are submitted in the tick before the save, so
    /// the peer that orders them is keeping all four hundred when the save is taken, and the loaded run has to
    /// apply them where the uninterrupted run applied them.
    /// </summary>
    [TestCase(1, 8)]
    [TestCase(8, 1)]
    public void Advance_AfterALoadOfASaveHoldingOrdersForLaterTicks_GivesTheSameHashTrailAsTheUninterruptedRun(
        int savedWith, int loadedWith) =>
        TheSameTrailAfterALoad(
            PathOf(TheMultiSlotScenario),
            ModuleCatalog.OfTheEngine,
            savedWith,
            loadedWith,
            SavedAt,
            RunTo,
            OrdersForTheTickAfterTheSave);

    /// <summary>
    /// Runs the scenario file at <paramref name="scenario"/> to <paramref name="runTo"/> uninterrupted, then twice more from a
    /// save taken at <paramref name="savedAt"/>: once from the snapshot in hand and once from the bytes a
    /// save file holds. Every one of them has to leave the same trail over the ticks after the save and end
    /// on the same state hash.
    /// </summary>
    internal static void TheSameTrailAfterALoad(
        string scenario,
        ModuleCatalog catalog,
        int savedWith,
        int loadedWith,
        long savedAt,
        long runTo,
        int ordersAtTheSave)
    {
        var file = ScenarioFile.ReadFrom(scenario);
        var hashedTicks = (int)runTo + 1;

        using var uninterrupted = ScenarioSessionRun.Of(file, catalog, savedWith, hashedTicks);
        uninterrupted.AdvanceTo(savedAt - 1);
        uninterrupted.SubmitTheFirstOrderOver(ordersAtTheSave);
        uninterrupted.AdvanceTo(runTo);
        var expected = uninterrupted.TrailAfter(savedAt);

        using var taken = ScenarioSessionRun.Of(file, catalog, savedWith, hashedTicks);
        taken.AdvanceTo(savedAt - 1);
        taken.SubmitTheFirstOrderOver(ordersAtTheSave);
        taken.AdvanceTo(savedAt);
        var saved = taken.StateToSave();
        var bytes = new MemoryStream();
        SaveWriter.Write(bytes, saved);

        using var fromTheSnapshot = ScenarioSessionRun.Of(file, catalog, loadedWith, hashedTicks);
        fromTheSnapshot.RestoreFrom(saved);
        fromTheSnapshot.AdvanceTo(runTo);

        using var fromTheBytes = ScenarioSessionRun.Of(file, catalog, loadedWith, hashedTicks);
        LoadInto(bytes, fromTheBytes);
        fromTheBytes.AdvanceTo(runTo);

        Assert.Multiple(() =>
        {
            Assert.That(expected, Is.Not.Empty, "the run left no trail to compare");
            Assert.That(
                OrdersForTicksNotRun(saved.Session!, taken.World.Tick),
                Is.GreaterThanOrEqualTo(ordersAtTheSave),
                "the orders the save carried for ticks the world had not run");
            Assert.That(fromTheSnapshot.TrailAfter(savedAt), Is.EqualTo(expected));
            Assert.That(fromTheBytes.TrailAfter(savedAt), Is.EqualTo(expected));
            Assert.That(
                fromTheBytes.World.FinalStateHash(), Is.EqualTo(uninterrupted.World.FinalStateHash()));
        });
    }

    /// <summary>The shipped scenario file of this name, as it is published beside the binary.</summary>
    internal static string PathOf(string scenario) =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", scenario + ".json");

    // How many of the orders a save carries are for a tick the world has not run, counting from the tick it
    // stands at: what a loaded game has to apply before it catches up, and what makes the case above more than
    // a plain snapshot round trip.
    private static int OrdersForTicksNotRun(SaveSession session, long standsAt)
    {
        var notRun = 0;
        for (var at = 0; at < session.CommandCount; at++)
        {
            if (session.GetCommand(at).TargetTick >= standsAt)
            {
                notRun++;
            }
        }

        return notRun;
    }

    // The save read back from its bytes into a run's own world, which is the path a game loads a save file by.
    private static void LoadInto(MemoryStream bytes, ScenarioSessionRun run)
    {
        var load = new SaveLoad(new MemoryStream(bytes.ToArray()), run.World, new SaveReadLimits());
        load.ReadTheSave();
        var loaded = load.RestoreTheWorld();
        run.Session.RestoreFrom(loaded.Session!);
    }
}
