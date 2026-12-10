// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's pair over many worlds: <c>engine:sweep-load-solo</c>, which runs each of 32 <c>core-load</c>
/// worlds alone through <c>econ run</c>'s path, and <c>engine:sweep-load</c>, which runs the same 32 as one
/// <c>econ sweep</c>. Both run on the suite's one pool of eight threads, so the sweep's cost is read against
/// the same worlds on the same threads in the same pass: the sweep's median world may cost at most a tenth
/// more than the same world run alone (goal.md, <c>Performance</c>). A measured tick here is one world's
/// whole life - built, ticked, reported - so what the pair measures is what the goal states its budget over,
/// and the zero-allocation rule is kept on the ticks themselves, where a simulation's rule is
/// (<see cref="SweepRun.BytesAllocatedInTicks"/>).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The scenario that runs each world alone: what the sweep's own times are read against.</summary>
    public const string SweepLoadSoloName = $"{Name}:sweep-load-solo";

    /// <summary>The scenario that sweeps the same worlds in one process on one pool.</summary>
    public const string SweepLoadName = $"{Name}:sweep-load";

    // The report's names for what a pass of either scenario did beside its times.
    private const string WorldsRunCountName = "worldsRun";
    private const string TickBytesCountName = "tickBytes";
    private const string TotalNanosecondsCountName = "totalNanoseconds";

    private readonly ulong[] _soloTrailFolds = new ulong[SweptWorldCount];
    private readonly ulong[] _sweptTrailFolds = new ulong[SweptWorldCount];

    private SweepRun? _sweep;
    private long _soloTickBytes;
    private long _soloNanoseconds;
    private long _sweptNanoseconds;
    private int _soloWorldsRun;
    private int _sweptWorldsRun;

    /// <summary>
    /// The pair as the suite hands them over, the solo worlds first: the sweep's limit is read against what
    /// they measured in the same pass.
    /// </summary>
    private BenchmarkScenario[] SweepLoadPair() =>
    [
        new(
            SweepLoadSoloName, NoWarmUpWorld, SweptWorldCount, SweptWorldBudget, StartSweepLoadSolo)
        {
            ParallelWork = CoreLoadWork,

            // A measured tick builds a world, which is loading, and loading runs as a background job and
            // never inside a tick (docs/design, section 4.2): the bytes of the pass are reported and judged
            // by no rule here, while the bytes of the worlds' own ticks are held to zero exactly, by the
            // tick below, which is where the rule applies.
            MayAllocate = true,
            Produced = () => TheTrailFoldsOf(_soloTrailFolds, _soloWorldsRun),
            Counts = () => CountsOf(_soloWorldsRun, _soloTickBytes, _soloNanoseconds),
        },
        new(SweepLoadName, NoWarmUpWorld, SweptWorldCount, SweptWorldBudget, StartSweepLoad)
        {
            ParallelWork = CoreLoadWork,
            MayAllocate = true,
            MedianLimit = ATenthOverAWorldRunAlone,
            Produced = () => TheTrailFoldsOf(_sweptTrailFolds, _sweptWorldsRun),
            Counts = () => CountsOf(_sweptWorldsRun, _sweep?.BytesAllocatedInTicks ?? 0, _sweptNanoseconds),
        },
    ];

    // A pass of its own for every start: the folds of the last pass's worlds go, so a sweep is never read
    // against trails from a pass before it. One world runs here first and is then forgotten - the pass's own
    // warm-up, as the worlds another scenario fills in its start are, since the first world of a process
    // compiles every method of this path and compilation allocates on the thread that runs it. The pass's
    // 32 worlds are the seeds the goal names and nothing else, so the warm-up is a world of its own here and
    // not a warm-up tick the scenario declares.
    private Action<long> StartSweepLoadSolo(TimeProvider time)
    {
        Array.Clear(_soloTrailFolds);
        _soloWorldsRun = 0;
        RunTheWorldAloneOf(FirstSweptSeed, time);
        Array.Clear(_soloTrailFolds);
        _soloTickBytes = 0;
        _soloNanoseconds = 0;
        _soloWorldsRun = 0;

        return world => RunTheWorldAloneOf(SeedOfTheWorld(world), time);
    }

    // A pass of its own for every start, as the solo scenario has: the sweep before it is disposed, so its
    // report file and its worlds' logs are closed before the next 32 worlds are measured. A sweep of one
    // world is swept and dropped first, for the reason the solo scenario warms up: a sweep of its own, so
    // the pass's own sweep holds the 32 worlds of the seeds the goal names and no other.
    private Action<long> StartSweepLoad(TimeProvider time)
    {
        _sweep?.Dispose();
        _sweep = null;
        using (var warmUp = TheSweepOf(new SeedRange(FirstSweptSeed, FirstSweptSeed), time))
        {
            warmUp.RunTheWorld(FirstSweptSeed);
        }

        Array.Clear(_sweptTrailFolds);
        _sweptNanoseconds = 0;
        _sweptWorldsRun = 0;
        _sweep = TheSweepOf(new SeedRange(FirstSweptSeed, LastSweptSeed), time);

        return world => SweepTheWorldOf(world, time);
    }

    private SweepRun TheSweepOf(SeedRange seeds, TimeProvider time) =>
        SweepRun.OpenedOn(
            _coreLoadJobs, SweptScenario(), seeds, BenchRunOptions(), time, ModuleCatalog.OfTheEngine);

    // One world of the pair, run alone exactly as econ run runs it: its own run folder, its own report and
    // log, the suite's pool. Its trail is kept as one number for the sweep to be held to.
    private void RunTheWorldAloneOf(ulong seed, TimeProvider time)
    {
        var scenario = SweptScenario() with { Seed = new WorldSeed(seed) };
        var started = time.GetTimestamp();
        using var run = TheRunOf(scenario, time);
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var tick = 0; tick < scenario.Ticks && run.AdvanceTick(); tick++)
        {
            // Every tick's own work is the run's, as it is under the verb.
        }

        _soloTickBytes += GC.GetAllocatedBytesForCurrentThread() - allocated;
        run.Finish();
        _soloNanoseconds += ScenarioMeasurement.Nanoseconds(
            time.GetTimestamp() - started, time.TimestampFrequency);
        _soloTrailFolds[_soloWorldsRun] = run.TrailFold;
        _soloWorldsRun++;
    }

    // One world of the sweep, through the verb's own path. It is held to the trail the same seed reached run
    // alone earlier in this pass: a swept world is the world of econ run and not a world of its own
    // (goal.md, *Done when*, "Sweeps").
    private void SweepTheWorldOf(long world, TimeProvider time)
    {
        var sweep = _sweep ?? throw new InvalidOperationException("The sweep was not started.");
        var started = time.GetTimestamp();
        sweep.RunTheWorld(SeedOfTheWorld(world));
        _sweptNanoseconds += ScenarioMeasurement.Nanoseconds(
            time.GetTimestamp() - started, time.TimestampFrequency);
        _sweptTrailFolds[world] = sweep.TrailFoldOfTheLastWorld;
        _sweptWorldsRun++;

        // Where the solo worlds ran before this pass, as they do in a pass of the whole suite, the swept
        // world has to have reached the same trail. Where they did not, the scenario's own median limit
        // already fails it for having nothing to be read against (ScenarioJudgement).
        if (_soloWorldsRun == SweptWorldCount && _sweptTrailFolds[world] != _soloTrailFolds[world])
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"The swept world of seed {SeedOfTheWorld(world)} left the trail 0x{_sweptTrailFolds[world]:X16}, where that seed run alone left 0x{_soloTrailFolds[world]:X16}."));
        }

        TheSweepAddedNoBytesPerTick(sweep);
    }

    // The sweep's own share of the zero-allocation rule: being swept may cost a world's ticks not one byte
    // over the same world run alone. What both allocate is the world filling itself - a swept world's 100
    // ticks are its fill, and an allocator's storage grows to the size its world may hold
    // (work/m1-rng-ids/questions.md, A9) - and that a tick of a world already at its size allocates nothing
    // with this very recording on is core-load-run-report's own pass (questions.md, A14).
    private void TheSweepAddedNoBytesPerTick(SweepRun sweep)
    {
        if (_soloWorldsRun != SweptWorldCount || _sweptWorldsRun != SweptWorldCount)
        {
            return;
        }

        if (sweep.BytesAllocatedInTicks > _soloTickBytes)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"The ticks of the sweep's worlds allocated {sweep.BytesAllocatedInTicks} bytes, where the same worlds run alone allocated {_soloTickBytes}: being swept may cost a tick nothing."));
        }
    }

    // The worlds' trails as one number each, so a reader of the report can compare the two scenarios' worlds
    // himself, and the pass says which worlds it really ran.
    private static string TheTrailFoldsOf(ulong[] folds, int worldsRun) =>
        string.Join(
            ",",
            folds.Take(worldsRun).Select(fold => FormattableString.Invariant($"0x{fold:X16}")));

    private static Dictionary<string, long> CountsOf(int worldsRun, long tickBytes, long nanoseconds) =>
        new(StringComparer.Ordinal)
        {
            [WorldsRunCountName] = worldsRun,
            [TickBytesCountName] = tickBytes,
            [TotalNanosecondsCountName] = nanoseconds,
        };

    // The scenario both run: the shipped core-load file over the ticks the goal names for a swept world.
    private static ScenarioFile SweptScenario() => ScenarioOfTheShippedCoreLoadFile(SweptWorldTicks);

    private static ulong SeedOfTheWorld(long world) => FirstSweptSeed + (ulong)world;

    // What the pair tells the verbs: the suite's own runs folder, hitch capture on as a run of either verb
    // has it, and no trace.
    private RunOptions BenchRunOptions()
    {
        var options = new RunOptions();
        options.Take(["--runs", BenchRuns.Path]);
        return options;
    }

    private void DisposeSweepLoad() => _sweep?.Dispose();
}
