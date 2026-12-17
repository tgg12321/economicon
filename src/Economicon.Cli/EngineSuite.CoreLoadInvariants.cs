// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's three rule-checking variants of <c>core-load</c>, the goal's <c>Performance</c> shape: the
/// same world as <c>core-load</c>, with the debug run's one switch on and its rules checked at the end of
/// every tick, beside the same world checking nothing but its systems' store access - what the ten rules'
/// cost is read against - and beside the same world with the ten rules registered and all checks off, which
/// says what a run that never checks pays for having them (work/m2-invariants-bundles/goal.md,
/// *Performance*). In a file of their own, as the eight-world diagnostics variants are
/// (EngineSuite.CoreLoadWorlds.cs).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>
    /// The name of the scenario the ten rules' cost is read against: <c>core-load</c> in a debug run,
    /// checking its systems' store access and its rules, of which it has none.
    /// </summary>
    public const string CoreLoadDebugRunName = $"{Name}:core-load-debug-run";

    /// <summary>The name of the goal's <c>Performance</c> scenario: the debug run with its ten rules.</summary>
    public const string CoreLoadInvariantsName = $"{Name}:core-load-invariants";

    /// <summary>
    /// The name of the scenario that holds the off path: the ten rules registered in a world that checks
    /// nothing, which is the tick players get.
    /// </summary>
    public const string CoreLoadInvariantsOffName = $"{Name}:core-load-invariants-off";

    // The report's names for what the variant's world really held, each a field of its own: a variant whose
    // rules were not registered, or whose world was not checking them, shows here rather than in its times.
    private const string InvariantCountName = "invariants";
    private const string CheckIntervalCountName = "checkInterval";

    // Every tick, which is the interval the goal's scenario is measured at (goal.md, *Performance*). Passed
    // in rather than left to the debug run's own default, so what the scenario measures is the number the
    // goal names and not whatever a world built without an interval gets.
    private const int CoreLoadChecksEveryTick = 1;

    private CoreLoadVariant? _coreLoadDebugRun;
    private CoreLoadVariant? _coreLoadInvariants;
    private CoreLoadVariant? _coreLoadInvariantsOff;

    // The three in the order one pass runs them: the debug run first, because the allowance on the rules'
    // median is read against the median it measures in the same pass.
    private BenchmarkScenario[] CoreLoadInvariantsVariants() =>
    [
        CoreLoadVariantScenario(
            CoreLoadDebugRunName, NoTickBudget, () => _coreLoadDebugRun,
            time => StartVariant(time, ref _coreLoadDebugRun, fieldBounds: 0, inADebugRun: true)),
        CoreLoadVariantScenario(
            CoreLoadInvariantsName, NoTickBudget, () => _coreLoadInvariants,
            time => StartVariant(
                time, ref _coreLoadInvariants, CoreLoadModule.ScenarioFieldBoundInvariants, inADebugRun: true),
            AtMostThreeTenthsOverTheDebugRun),
        CoreLoadVariantScenario(
            CoreLoadInvariantsOffName, CoreLoadBudget, () => _coreLoadInvariantsOff,
            time => StartVariant(
                time, ref _coreLoadInvariantsOff, CoreLoadModule.ScenarioFieldBoundInvariants,
                inADebugRun: false),
            AtMostATenthOverCoreLoad),
    ];

    // One variant. Its world is core-load's, so it reports what core-load reports: the parallel work its
    // tick cuts, what each of its twelve systems took, the state its last tick left, and the bytes the
    // pool's threads allocated beside the tick thread's own, which the verb holds to the zero-byte rule.
    private static BenchmarkScenario CoreLoadVariantScenario(
        string name, TickBudget budget, Func<CoreLoadVariant?> latestPass, Func<TimeProvider, Action<long>> start,
        AddedCostLimit? addedCostLimit = null) =>
        new(name, CoreLoadWarmUpTicks, CoreLoadMeasuredTicks, budget, start)
        {
            ParallelWork = CoreLoadWork,
            AddedCostLimit = addedCostLimit,
            Systems = () => SystemTimesOf(latestPass()?.World),
            AllocatedOnOtherThreads = () => latestPass()?.AllocatedOnWorkers ?? 0,
            StateHashes = () => StateHashesOf(latestPass()?.World),
            Counts = () => WhatItsWorldChecked(latestPass()),
        };

    // What the variant's world held itself to, which is what says it really checked: the rules it registered
    // and how many ticks apart it checked them. Zero and zero for the two that check nothing.
    private static Dictionary<string, long> WhatItsWorldChecked(CoreLoadVariant? latestPass) =>
        new(StringComparer.Ordinal)
        {
            [LiveEntityCountName] = latestPass?.World.Entities.LiveCount ?? 0,
            [InvariantCountName] = latestPass?.World.InvariantCount ?? 0,
            [CheckIntervalCountName] = latestPass?.World.CheckInterval ?? 0,
        };

    // A pass of its own for every start, as core-load's is: the world a pass churns is built and filled in
    // its own start, so the first measured tick costs what the last one does, and the pass before it is
    // disposed first so its sampler's meters and its log's thread are gone before this one is measured.
    private Action<long> StartVariant(
        TimeProvider time, ref CoreLoadVariant? latestPass, int fieldBounds, bool inADebugRun)
    {
        latestPass?.Dispose();
        var pass = new CoreLoadVariant(time, _coreLoadJobs, fieldBounds, inADebugRun);
        latestPass = pass;
        pass.Fill();

        return _ => pass.World.Advance();
    }

    // The three variants' worlds, their logs and their samplers end with the suite.
    private void DisposeCoreLoadInvariants()
    {
        _coreLoadDebugRun?.Dispose();
        _coreLoadInvariants?.Dispose();
        _coreLoadInvariantsOff?.Dispose();
    }

    /// <summary>
    /// One pass of a <c>core-load</c> variant: the world built the way the suite builds core-load's, with
    /// the rules its module registers and the switch a debug run has, and the sampler, log and worker byte
    /// count that pass holds.
    /// </summary>
    private sealed class CoreLoadVariant : IDisposable
    {
        private readonly CoreLoadModule _module;
        private readonly MetricSampler _metrics;
        private readonly JsonLinesLog _log;
        private readonly JobScheduler _jobs;
        private WorkerBytes? _workers;

        internal CoreLoadVariant(TimeProvider time, JobScheduler jobs, int fieldBounds, bool inADebugRun)
        {
            _jobs = jobs;
            _module = new CoreLoadModule { FieldBoundInvariants = fieldBounds };
            _metrics = new MetricSampler(RingCapacity);
            _log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
            World = new WorldBuilder([_module])
            {
                Seed = new WorldSeed(Seed),
                Time = time,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(time, RingCapacity, CoreLoadThreads),
                Jobs = jobs,
                ChunkSize = CoreLoadModule.ScenarioChunkSize,
                MaximumLiveEntityIds = _module.Entities,
                StartingEntityRows = _module.EntitiesPerArchetype,
                StartingEntityCommands = _module.ChurnPerTick,
                TimedTickCapacity = CoreLoadMeasuredTicks,

                // Every store hashed every tick and one hash tick kept, as core-load's world is: the trail
                // is read once after the pass, through the world's state hashes.
                CheckpointInterval = CoreLoadHashesEveryTick,
                HashTickCapacity = 1,

                // The switches a debug run has, and with them the rules: a variant measured as the tick
                // players get has them off and checks neither (questions.md, A3). Hashing every store every
                // tick adds nothing to a world that checkpoints every tick, but the debug run has it as a
                // debug run would.
                ChecksStoreAccess = inADebugRun,
                HashesEveryStoreEveryTick = inADebugRun,
                CheckInterval = inADebugRun ? CoreLoadChecksEveryTick : null,
            }.Build();
        }

        internal World World { get; }

        /// <summary>
        /// The bytes the pool's threads have allocated running this pass's chunks; none before it has
        /// filled, which is where the reading of the pool is taken.
        /// </summary>
        internal long AllocatedOnWorkers => _workers?.Read() ?? 0;

        /// <summary>
        /// Runs the world's fill ticks, which are the pass's setup and no tick it measures, and then takes
        /// the reading of the pool, so the threads it meets are the threads that will run the measured ticks.
        /// </summary>
        internal void Fill()
        {
            for (var fill = 0; fill < _module.FillTicks; fill++)
            {
                World.Advance();
            }

            _workers = new WorkerBytes(_jobs, CoreLoadThreads);
        }

        // The sampler holds its meters and the log its own writing thread until each is disposed; the log
        // goes after the stream it writes, so every line of a pass is in the stream first.
        public void Dispose()
        {
            _metrics.Dispose();
            _log.Dispose();
        }
    }
}
