// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's save-load scenario: one save of <c>autosave-load</c>'s world read off a file and restored
/// into a world built fresh for every tick, which is the load a game runs when a player opens a save. The
/// save, the world it is of and the world each tick loads into are made outside the timing
/// (<see cref="SavedWorldLoad"/>).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The scenario's name in the suite and in the baselines.</summary>
    public const string SaveLoadName = $"{Name}:save-load";

    // A load of a second and more gets the shortest count that still has a median of its own: 9 measured
    // ticks put it on the fifth, and the slowest is also the 99th percentile, which judges it no more
    // loosely, because all three of the budget's numbers are the same 2 s. Each tick builds a world of a
    // hundred megabytes beside its load, so a longer pass buys steadiness at minutes of the nightly job.
    private const int SaveLoadWarmUpTicks = 2;
    private const int SaveLoadMeasuredTicks = 9;

    // The whole load: read, decompress, check, remap and restore, as goal.md's *Performance* budgets it
    // (work/m2-saves/goal.md, row 8). One number for all three readings: the goal names a load and not a
    // tail, and a scenario of nine ticks has no tail to speak of.
    private static readonly TickBudget SaveLoadBudget = new(
        Median: TimeSpan.FromSeconds(2),
        Percentile99: TimeSpan.FromSeconds(2),
        Maximum: TimeSpan.FromSeconds(2));

    private SavedWorldLoad? _saveLoad;

    /// <summary>The size of the save file the last pass's loads read, or zero before a pass.</summary>
    public long SaveLoadSaveBytes => _saveLoad?.SaveBytes ?? 0;

    private BenchmarkScenario SaveLoadScenario() =>
        new(SaveLoadName, SaveLoadWarmUpTicks, SaveLoadMeasuredTicks, SaveLoadBudget, StartSaveLoad)
        {
            // The world of the tick about to run, built between the ticks so no tick pays for it.
            BeforeEachTick = tick => _saveLoad!.BuildTheWorldToLoadInto(tick),
            Produced = () => _saveLoad!.WhatItLoaded(),
            Counts = () => _saveLoad!.Counts(),
            // The final state hash and no store hashes: a restored world holds no hash trail until it ticks
            // (RestoredHashTrailTests), and this world never ticks, so the one number the save carries is
            // what it can say. Produced names it beside the save's own.
            StateHashes = () => new ScenarioStateHashes(_saveLoad!.LoadedStateHash, []),
            Faults = () => _saveLoad!.Faults(),

            // A load allocates: the bytes it reads, the chunks it decompresses and the stores it grows to
            // hold the saved world are its work. The report prices them, and the scenario's own byte count
            // is the pass's, which holds the worlds built between its ticks too (SavedWorldLoad.Counts).
            MayAllocate = true,
        };

    private Action<long> StartSaveLoad(TimeProvider time)
    {
        // Its world, the world of its last tick and the save between them are a hundred megabytes and more,
        // so the pass before this one goes first (StartAutosaveLoad).
        _saveLoad?.Dispose();
        _saveLoad = null;

        // The pool and the thread count core-load's and autosave-load's worlds are built on, so the world
        // this save is of is the same world at the same size.
        var load = new SavedWorldLoad(time, _coreLoadJobs, CoreLoadThreads, SaveLoadWarmUpTicks);
        _saveLoad = load;

        return load.RunLoad;
    }

    // The world, the save file and the samplers of the last pass, in one method so the suite's Dispose stays
    // inside the branch count the build allows.
    private void DisposeSaveLoad() => _saveLoad?.Dispose();
}
