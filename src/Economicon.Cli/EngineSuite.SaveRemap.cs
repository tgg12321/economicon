// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's save-remap scenario: <c>save-load</c>'s save, written by a run whose pack list numbers content
/// one way and read back by a run that numbers it another, with 100,000 content references in the saved world
/// for the remap stage to rewrite (work/m3-save-pack-changes/goal.md, *Performance*). The whole load is the
/// tick, as in <c>save-load</c>, and the remap stage's own nanoseconds are reported beside the other four, so
/// what the pack change costs is read on its own and not out of the load's total.
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The scenario's name in the suite and in the baselines.</summary>
    public const string SaveRemapName = $"{Name}:save-remap";

    // save-load's counts: a load of a second and more, nine measured ticks for a median of its own, and two
    // warm-ups, each tick building a world of a hundred megabytes beside its load (SaveLoad).
    private const int SaveRemapWarmUpTicks = 2;
    private const int SaveRemapMeasuredTicks = 9;

    // What the remap stage may cost a load: 20 ms on top of the load, as goal.md's *Performance* budgets it.
    // Judged per measured load, not over the pass, so one slow remap cannot hide behind eight fast ones.
    private const long SaveRemapCostNanoseconds = 20L * 1000 * 1000;

    // The whole load again, and the same three numbers: this scenario measures save-load's load with a remap
    // in it, and the remap's own share is the budget this goal set (SaveRemapCostNanoseconds), which the
    // scenario's faults judge rather than its tick budget.
    private static readonly TickBudget SaveRemapBudget = new(
        Median: TimeSpan.FromSeconds(2),
        Percentile99: TimeSpan.FromSeconds(2),
        Maximum: TimeSpan.FromSeconds(2));

    // The two pack lists the pass saves and loads over, written and loaded when the scenario first starts and
    // not in the suite's constructor, so a run of any other scenario neither writes the pack nor loads 20,000
    // defs twice (CoreLoadWorldsFromContent does the same with its one database).
    private SaveRemapContent? _saveRemapContent;

    private SavedWorldLoad? _saveRemap;

    private BenchmarkScenario SaveRemapScenario() =>
        new(SaveRemapName, SaveRemapWarmUpTicks, SaveRemapMeasuredTicks, SaveRemapBudget, StartSaveRemap)
        {
            // The world of the tick about to run, built between the ticks so no tick pays for it.
            BeforeEachTick = tick => _saveRemap!.BuildTheWorldToLoadInto(tick),
            Produced = () => _saveRemap!.WhatItLoaded(),
            Counts = () => _saveRemap!.Counts(),
            Faults = this.WhatTheRemapFaulted,

            // A load allocates, and this one also holds two content databases of 20,000 defs (SaveLoad).
            MayAllocate = true,
        };

    private Action<long> StartSaveRemap(TimeProvider time)
    {
        // Its world, the world of its last tick and the save between them are a hundred megabytes and more,
        // so the pass before this one goes first (StartSaveLoad).
        _saveRemap?.Dispose();
        _saveRemap = null;
        _saveRemapContent ??= new SaveRemapContent();

        // The pool and the thread count core-load's and save-load's worlds are built on, so the world this
        // save is of is the same world at the same size and the two scenarios can be read against each other.
        var load = new SavedWorldLoad(
            time, _coreLoadJobs, CoreLoadThreads, SaveRemapWarmUpTicks, _saveRemapContent);
        _saveRemap = load;

        return load.RunLoad;
    }

    // The world, the save file and the samplers of the last pass, in one method so the suite's Dispose stays
    // inside the branch count the build allows. The packs the fixture wrote stay in the machine's temporary
    // folder for the next run to find unchanged (BenchPackFixture), as every bench pack does.
    private void DisposeSaveRemap() => _saveRemap?.Dispose();

    // Both of the pass's faults: whether every load came back on this run's numbering, and whether the remap
    // stage stayed inside the cost the goal gave it. The counts are read off the pass, which is where the
    // stage's nanoseconds are summed, so the budget is judged on the number the report shows.
    private IReadOnlyList<string> WhatTheRemapFaulted()
    {
        var load = _saveRemap!;
        var counts = load.Counts();
        return
        [
            .. load.Faults(),
            .. SavedWorldLoad.RemapCostFaults(
                counts["loadsMeasured"], counts["remapNanoseconds"], SaveRemapCostNanoseconds),
        ];
    }
}
