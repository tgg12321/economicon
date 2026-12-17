// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A mod's own game carries on from a save the same way the engine's does: the stand-in mod's two-slot
/// scenario is run to a tick, handed to a fresh world as a snapshot and as save bytes, and both carry on to
/// the end leaving the trail the uninterrupted run left (work/m2-saves/goal.md, A mod can use it).
/// </summary>
/// <remarks>
/// The mod reaches all of this through the engine's public API alone: its modules go in through the catalog
/// a host hands them to, and nothing of the engine names the mod - EngineSources_NameTheStandInModNowhere
/// searches every file under src/ for it. The bug this catches is a save path that carries the engine's own
/// stores and sessions and not a mod's, which no engine scenario would show.
/// </remarks>
public class TestModSessionContinuationTests
{
    // The mod's two-slot scenario, whose desk takes orders from both slots.
    private const string TheModsScenario = "dispatch";

    // The tick the save is taken at and the tick both runs end on, as the goal names them.
    private const int SavedAt = 300;
    private const int RunTo = 600;

    // The mod's run submits nothing over the orders its own script holds; the engine's multi-slot scenario
    // carries the case where the save holds orders for a tick the world has not run.
    private const int NoOrdersBeyondTheScript = 0;

    [TestCase(1, 1)]
    [TestCase(8, 8)]
    [TestCase(1, 8)]
    [TestCase(8, 1)]
    public void Advance_AfterALoadAtTick300_GivesTheSameHashTrailAsTheModsUninterruptedRunTo600(
        int savedWith, int loadedWith) =>
        ScenarioSessionContinuationTests.TheSameTrailAfterALoad(
            Path.Combine(ModScenarios.Folder, TheModsScenario + ".json"),
            ModScenarios.Catalog(),
            savedWith,
            loadedWith,
            SavedAt,
            RunTo,
            NoOrdersBeyondTheScript);
}
