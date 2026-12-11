// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The suite's autosave scenario, <c>engine:autosave-load</c>: the <c>core-load</c> world plus one table
/// store of a million rows by four 8-byte columns registered as a 1,000 by 1,000 grid, filled at setup and
/// not written by a tick, with an autosave every hundred ticks whose copy is counted in the tick it is taken
/// in (goal.md, <c>Performance</c>). Compression and writing run on a thread of <c>econ</c>'s own and are in
/// no tick. In a file of its own, as <c>core-load</c> and <c>command-load</c> are, and with its size and its
/// budget here rather than in EngineSuite.Budgets.cs, which is at the length the guard scan allows.
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The name of the scenario, which its own report and its baseline are read by.</summary>
    public const string AutosaveLoadName = $"{Name}:autosave-load";

    private AutosaveLoad? _autosaveLoad;

    /// <summary>
    /// Whether the suite runs alone in its process, as under <c>econ bench</c>, so a budget read off the
    /// whole process's counters measures the suite alone and is judged. False for a suite run inside another
    /// host, such as a test's, where those counters also count every other thread's work.
    /// </summary>
    internal bool AloneInItsProcess { get; init; }

    // autosave-load's definition: core-load's world plus the million-row grid, an autosave every hundred
    // ticks, a thousand measured ticks (goal.md, Performance). The warm-up is core-load's 300 ticks, for its
    // reason - three turnovers of the churn, where the free list and the tables reach the shape a long run
    // holds them in - and it takes three autosaves of its own on the way (progress.md, T7). What makes the
    // first measured save cost what the last one does is the writer giving every pooled copy its buffers
    // when it is built, not those three saves: with a copy a save, the measured saves are each the first
    // through their own copy (SnapshotWriter). Exactly a thousand measured ticks, not core-load's odd
    // 1,001: the goal asks for a thousand and for the ten saves a thousand gives at one every hundred.
    internal const int AutosaveLoadWarmUpTicks = 300;
    internal const int AutosaveLoadMeasuredTicks = 1_000;

    private const int AutosaveLoadSaveEveryTicks = 100;

    // Every save the run asks for, the warm-up's among them.
    private const int AutosaveLoadSaveCount =
        (AutosaveLoadWarmUpTicks + AutosaveLoadMeasuredTicks) / AutosaveLoadSaveEveryTicks;

    // The numbers the run saves by, none of them the load's own (AutosaveSaving): an autosave every hundred
    // ticks; chunks of 256 KiB, the size T6's benchmark chose; and read limits sized from the snapshot - a
    // chunk may decompress to its own stated size and no more, and a whole save to four times this world's
    // 36.6 MB (progress.md, T1 and T6).
    //
    // A pooled copy for every save the run takes, and not the two a save of this world needs on the owner's
    // PC: how far the writing thread falls behind is the machine's, not the scenario's. On a four-core runner
    // the eight tick workers leave that thread under half a core, so a save there takes longer than the
    // hundred ticks between two saves, the pool of two filled, and 3 of the 13 saves were refused - a run
    // that saved less than it says and could not load back the ten snapshots the goal asks for
    // (progress.md, T11). With a copy a save no pool can fill, so no save is refused on any machine; the
    // copies the writer gets behind on are written after the measured ticks, where the wait costs them
    // nothing. It costs the pass the copies' buffers, 13 x 36.5 MB, held for the pass and freed with it.
    internal static readonly AutosaveSaving AutosaveLoadSaving = new(
        EveryTicks: AutosaveLoadSaveEveryTicks,
        PooledCopies: AutosaveLoadSaveCount,
        ChunkSizeBytes: 256 * 1024,
        MaxChunkBytes: 256 * 1024,
        MaxUncompressedBytes: 150_000_000);

    // The epic's provisional budget for the scenario is core-load's own, with the autosave's copy inside the
    // tick it is taken in: every tick at most 13.9 ms, and the ticks without a save within core-load's
    // median of 4 ms and 99th percentile of 6.9 ms (goal.md, Performance). The three numbers are read off one
    // sample of a thousand ticks, ten of which take a save, and that is enough to hold both halves of the
    // promise: at the nearest rank this measurement takes percentiles at (ScenarioMeasurement.AtPercent) the
    // median of a thousand ticks is the 500th and the 99th percentile the 990th, so even if all ten save
    // ticks were the ten slowest they would sit above both, and only the maximum - the number the goal puts
    // the save ticks under - can be one of them. A provisional budget may be tightened and never loosened.
    // Read rather than copied into a field of its own: a static field of one part of this class may not be
    // initialized when another part's is (MA0195).
    private static TickBudget AutosaveLoadBudget => CoreLoadBudget;

    // The scenario as the suite hands it over, as core-load's is. Beside that scenario's own fields it
    // carries every save it took, what the run found wrong with its own measured ticks, and the collections
    // and the saving numbers of the pass.
    private BenchmarkScenario AutosaveLoadScenario() =>
        new(
            AutosaveLoadName, AutosaveLoadWarmUpTicks, AutosaveLoadMeasuredTicks, AutosaveLoadBudget,
            StartAutosaveLoad)
        {
            // The grid adds no parallel work: the tick cuts core-load's chunks and no others.
            ParallelWork = CoreLoadWork,
            Systems = () => SystemTimesOf(_autosaveLoad?.World),

            // The tick hands its chunks to the suite's pool, whose threads no other thread can read the
            // count of. The thread the saves are written on is not one of them and is not on this count:
            // the zero-byte rule is about the sim thread and the tick workers (goal.md, autosave-load).
            AllocatedOnOtherThreads = () => _autosaveLoad?.Workers.Read() ?? 0,
            StateHashes = () => StateHashesOf(_autosaveLoad?.World),
            Counts = () => TheRun().Counts(),
            Saves = () => TheRun().Saves(),
            Faults = AutosaveLoadFaults,
        };

    // The no-collection budget is judged only by the suite econ bench builds, whose process runs nothing
    // else: the collection counters are the whole process's, so a suite run inside a test host would be
    // failed by any other test's collection (work/m2-snapshots/questions.md, Q2). Anywhere else the pass
    // reports its collections and is judged on its saves.
    private IReadOnlyList<string> AutosaveLoadFaults()
    {
        var run = TheRun();
        return AloneInItsProcess
            ? [.. AutosaveLoad.CollectionBudgetFaults(run.Counts()), .. run.Faults()]
            : run.Faults();
    }

    // A pass of its own for every start, as the suite's other world scenarios have. The pass before this one
    // goes first and not last: its world, its pooled copies and the large grid are a hundred megabytes, and
    // two passes' worth at once is memory this run never needs.
    private Action<long> StartAutosaveLoad(TimeProvider time)
    {
        _autosaveLoad?.Dispose();
        _autosaveLoad = null;
        var load = new AutosaveLoad(
            time,
            _coreLoadJobs,
            new AutosaveLoadRun(
                new CoreLoadModule(),
                new AutosaveLoadModule(),
                CoreLoadThreads,
                CoreLoadModule.ScenarioChunkSize,
                AutosaveLoadWarmUpTicks,
                AutosaveLoadMeasuredTicks),
            AutosaveLoadSaving,
            static () => new SaveToNowhereStream());
        _autosaveLoad = load;

        return load.RunTick;
    }

    // The run of the latest pass, which the report reads after it. A report read before a pass has nothing
    // to read, as the state hashes of a world scenario have.
    private AutosaveLoad TheRun() =>
        _autosaveLoad
        ?? throw new InvalidOperationException("The scenario has not run, so it has taken no save.");
}
