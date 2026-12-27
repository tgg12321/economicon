// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using IdleGame;

namespace Economicon.Cli;

/// <summary>
/// The idle game's benchmark suite, <c>idle</c>: <c>game-load</c>, a tick of the whole sample game - founding,
/// working, auto-selling, trading and reporting - over the hundred thousand workshops the game's goal measures
/// a tick at (work/m7-idle-rules/goal.md, *Performance*), and <c>catch-up</c>, eight hours of time away caught
/// up in a normal game through the game's own bounded slices. A suite of its own, as the
/// presentation one is, because a game's scenarios are not the engine's: a pass of <c>econ bench engine</c>
/// must not spend minutes on a game's world, and whoever times the game asks for the game. A game in a repo
/// of its own declares its suite exactly like this and hands it to <c>econ bench</c> the same way
/// (<see cref="BenchCommand.Run"/>). The suite keeps what the latest pass made, as the engine's does, so what
/// really ran can be read after the pass. Public so the tests can run it.
/// </summary>
public sealed partial class IdleGameSuite : IDisposable
{
    /// <summary>The suite's name: the pack part of the scenario below. <c>econ bench idle</c> runs it.</summary>
    public const string Name = "idle";

    /// <summary>The scenarios' full names, which <c>econ bench</c> reports them under.</summary>
    public const string GameLoadName = $"{Name}:game-load";
    public const string CatchUpName = $"{Name}:catch-up";

    /// <summary>
    /// How long a game the catch-up scenario opens was put down for: the eight hours the epic budgets
    /// catching up at (work/m7-sample-game/goal.md, *Performance*).
    /// </summary>
    public const int HoursAway = 8;

    /// <summary>
    /// The ticks eight hours away are at the rate this game plays at, which is what a catch-up really runs:
    /// the game takes no shortcut formula, so the wait is a tick for every tick missed
    /// (work/m7-sample-game/goal.md, *Decisions already made*).
    /// </summary>
    public const long TicksAway = HoursAway * 60L * 60 * CatchUp.TicksPerSecond;

    /// <summary>
    /// How many slices those ticks take at the size of the game's own slice. A slice is what the scenario
    /// measures, because a slice is the unit the game catches up in: the simulation runs one, the thread
    /// that draws collects it a frame later and asks for the next (<c>IdleGame.Run.CatchingUp</c>).
    /// </summary>
    public const int SlicesAway = (int)(TicksAway / CatchUp.TicksPerSlice);

    /// <summary>
    /// How many threads the game's tick splits its workshops over: the eight the engine's full-size world
    /// scenarios are measured on (<see cref="EngineSuite.CoreLoadThreads"/>), so the two are read beside
    /// each other.
    /// </summary>
    public const int ThreadCount = EngineSuite.CoreLoadThreads;

    // The report's name for how many workshops stood through the pass, which says the pack opened the game
    // at the size the budget is a promise about.
    private const string WorkshopsStandingCountName = "workshopsStanding";

    // What the catch-up reports of itself: the ticks the game missed, the ticks it really ran and the slices
    // it took to run them.
    private const string TicksMissedCountName = "ticksMissed";
    private const string TicksRunCountName = "ticksRun";
    private const string SlicesRunCountName = "slicesRun";

    // The scenario's size. A hundred warm-up ticks are well past the first ticks, where the work's chunk
    // buffers grow once to the shape every later tick finds them in (Workshops.Work), and 1,001 measured
    // ticks are the engine's core-load count: the goal asks for a thousand of them, and an odd count puts the
    // median on the middle tick rather than the lower of two.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 1_001;

    // The catch-up's window, in slices. One warm-up slice is 200 ticks, well past the first ticks where the
    // work's chunk buffers grow once, and the rest are measured: warm-up and measured together are the whole
    // absence, because a catch-up runs the ticks the game missed and not one more, so a window that did not
    // add up to them would measure a shorter absence than the scenario is named for. An odd count of measured
    // slices puts the median on the middle one rather than the lower of two.
    private const int CatchUpWarmUpSlices = 1;
    private const int MeasuredSlices = SlicesAway - CatchUpWarmUpSlices;

    // The profiler's zone ring, which wraps many times over in a pass, as the engine suite's does: every tick
    // pays what a tick of a long run pays for its zones.
    private const int RingCapacity = 4_096;

    // The budget T9 measured on the owner's PC, an AMD Ryzen 9 9950X3D (progress.md, T9). Twelve Release
    // passes on a quiet machine read medians of 121.3 to 138.2 us, 99th percentiles of 154.7 to 195.8 us and
    // worst ticks of 177.8 to 317.0 us; twelve more, taken while other lanes built beside them at about half
    // the machine, read medians of 171.3 to 222.6 us and 99th percentiles of 181.6 to 1438.0 us. The median
    // is 1.9x the slowest median of either set, the multiplier the engine suite's budgets are set by, because
    // the owner games and other lanes build while a pass runs and a budget that only holds on an idle PC is
    // wrong (docs/agents/workflow.md); the 99th percentile is five times the worst quiet one, which is what
    // that same load costs the tail. The maximum keeps the whole frame at 144 fps (docs/design, section 9):
    // on this PC the worst tick read 0.18 to 0.32 ms quiet and 15 to 31 ms with ten dotnet builds beside it,
    // where the eight worker threads a tick splits over wait on the scheduler, so a maximum in microseconds
    // would fail on the load of the moment rather than on a slower game, while a tick that cost a whole frame
    // is a hitch whatever the load. A miss measured beside other lanes is timed again on a quiet machine
    // before it is treated as a fault, and a provisional budget may be tightened from a measurement and never
    // loosened (goal.md, *Performance*).
    private static readonly TickBudget GameLoadBudget = new(
        Median: TimeSpan.FromMicroseconds(350),
        Percentile99: TimeSpan.FromMilliseconds(1),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    // The budget T7 proposes for catching up, from eight Release passes on the owner's PC on 2026-12-26
    // (progress.md, T7): four with another build running beside them read medians of 2.462 to 2.880 ms a
    // slice, 99th percentiles of 4.397 to 12.873 ms and worst slices of 39.9 to 131.3 ms; four on a quieter
    // machine read 1.463 to 2.229 ms, 1.726 to 4.632 ms and 2.6 to 7.8 ms. Every pass ran all 576,000 ticks
    // in 2,880 slices at 0 bytes and ended on the same final state hash. A slice is 200 ticks, so the median
    // is 7.3 to 14.4 us a tick at a thousand workshops, and eight hours away is a wait of 4.2 to 8.3 seconds.
    // The median of 6 ms is 2.1x the slowest median measured, the kind of headroom the game-load budget
    // carries over its own measurements, and holds that wait under 17.3 seconds; the 99th percentile of 30 ms
    // is 2.3x the worst tail seen and, over the 29 slices a percentile of a pass is, adds under a second to
    // it. The maximum is not the frame budget the game-load scenario's is: the thread that draws asks for a
    // slice and collects it a frame later, so it never waits for one (IdleGame.Run.CatchingUp), and what a
    // long slice costs is a progress line that looks frozen. A quarter of a second is where a player would
    // see that, and about twice the worst slice measured beside another build. No baseline is recorded for
    // this scenario here; the timing on the owner's quiet PC and the first baseline are T9's, and a miss
    // beside other lanes is timed again quiet before it is treated as a fault (goal.md, *Performance*).
    private static readonly TickBudget CatchUpBudget = new(
        Median: TimeSpan.FromMilliseconds(6),
        Percentile99: TimeSpan.FromMilliseconds(30),
        Maximum: TimeSpan.FromMilliseconds(250));

    // The pool the game's tick hands its chunks to, which ends with the suite, as the engine suite's does.
    private readonly JobScheduler _jobs = new(ThreadCount);

    private IdleGameLoad? _game;
    private WorkerBytes? _workers;
    private IdleGameLoad? _away;
    private CatchUp? _catchUp;
    private WorkerBytes? _awayWorkers;

    /// <summary>
    /// The suite's scenarios, in the order a pass runs them: the two that turn the simulation first, because
    /// they need no window, then the drawn rows, each of which owns SDL for the life of its pass
    /// (<see cref="DrawnScenarios"/>). A machine with no device of its own still measures the two above them.
    /// Nothing of them runs until one starts.
    /// </summary>
    public BenchmarkScenario[] Scenarios() =>
        [GameLoadScenario(), CatchUpScenario(), GameFrameScenario(), .. DrawnScenarios()];

    /// <summary>
    /// Closes the worlds of the latest pass, their logs' threads and meters, the window and device of the
    /// latest drawn pass, and the pool.
    /// </summary>
    public void Dispose()
    {
        _game?.Dispose();
        _away?.Dispose();

        // The drawn scene before the pool: it owns a window and a GPU device, which one process may have
        // open once (GameHost).
        ReleaseTheLatestDrawnPass();
        _jobs.Dispose();
    }

    private BenchmarkScenario GameLoadScenario() =>
        new(GameLoadName, WarmUpTicks, MeasuredTicks, GameLoadBudget, StartTheGame)
        {
            ParallelWork = TheWorkOfATick,

            // What each of the game's systems took, which the report turns into that system's median, 99th
            // percentile and maximum: a tick that slowed says which part of the game slowed.
            Systems = () => _game is null ? [] : WorldSystemTimes.Of(_game.World),
            StateHashes = TheStateItLeft,

            // The tick hands its chunks to the suite's pool, so the verb holds those threads' bytes to the
            // zero-byte rule with the tick thread's own.
            AllocatedOnOtherThreads = () => _workers?.Read() ?? 0,
            Counts = HowManyStood,

            // What the pass's workshops made in all: a number that rises on every tick a run finishes, so a
            // pass that skipped a tick or elided its work reaches another one.
            Produced = () => FormattableString.Invariant($"{_game?.Made ?? 0} units of goods made"),
        };

    private BenchmarkScenario CatchUpScenario() =>
        new(CatchUpName, CatchUpWarmUpSlices, MeasuredSlices, CatchUpBudget, StartCatchingUp)
        {
            ParallelWork = WorkOfATickOver(IdleGameCrowd.ANormalGame),

            // One slice of the systems' times, which is what the world keeps: every slice of a catch-up is
            // the same work, so the slice the pass ended on says which part of the game the wait is in.
            Systems = () => _away is null ? [] : WorldSystemTimes.Of(_away.World),
            StateHashes = () => WorldStateHashes.Of(
                _away?.World ?? throw new InvalidOperationException(
                    "The scenario has not run, so its world has no hashes.")),
            AllocatedOnOtherThreads = () => _awayWorkers?.Read() ?? 0,

            // What the catch-up was asked for and what it really ran: a reader sees that every tick of the
            // absence was run, a slice at a time, and no tick more (CatchUp).
            Counts = HowFarItCaughtUp,
            Faults = WhatTheCatchUpLeftUndone,
            Produced = () => FormattableString.Invariant($"{_away?.Made ?? 0} units of goods made"),
        };

    // 100,000 workshops cut into chunks of 1,024 over eight threads: the split the game's own work reports
    // (Workshops.Work, idle:workshops.chunks).
    private static ParallelWork TheWorkOfATick =>
        WorkOfATickOver(IdleGameCrowd.TheLargeSave);

    // A crowd cut into the same chunks over the same threads, whatever its size.
    private static ParallelWork WorkOfATickOver(IdleGameCrowd crowd) =>
        new(ThreadCount, IdleGameLoad.ChunkSize, ((crowd.Workshops - 1) / IdleGameLoad.ChunkSize) + 1);

    private ScenarioStateHashes TheStateItLeft() =>
        WorldStateHashes.Of(
            _game?.World ?? throw new InvalidOperationException(
                "The scenario has not run, so its world has no hashes."));

    private Dictionary<string, long> HowManyStood() =>
        new(StringComparer.Ordinal) { [WorkshopsStandingCountName] = _game?.Standing ?? 0 };

    private Dictionary<string, long> HowFarItCaughtUp()
    {
        var progress = _catchUp?.Progress ?? default;
        return new Dictionary<string, long>(StringComparer.Ordinal)
        {
            [TicksMissedCountName] = progress.TicksMissed,
            [TicksRunCountName] = progress.TicksDone,
            [SlicesRunCountName] = progress.SlicesDone,
        };
    }

    // A pass that stopped short of the absence measured something other than catching an absence up, so the
    // scenario says so rather than reporting a median of a window it never filled.
    private string[] WhatTheCatchUpLeftUndone()
    {
        var progress = _catchUp?.Progress ?? default;
        return progress.TicksDone == progress.TicksMissed
            ? []
            : [FormattableString.Invariant(
                $"The catch-up ran {progress.TicksDone} of the {progress.TicksMissed} ticks the game missed, in {progress.SlicesDone} slices.")];
    }

    // A pass of its own for every start, as the game-load scenario has: the game's content is loaded and a
    // normal game's workshops are founded in the start, so the ticks of every slice are ticks of the standing
    // game. The absence is the whole eight hours and the slice is the game's own, so a pass runs the warm-up
    // slice and the measured ones and lands exactly on the last tick the game missed.
    private Action<long> StartCatchingUp(TimeProvider time)
    {
        var load = new IdleGameLoad(
            time, _jobs, ThreadCount, RingCapacity, CatchUp.TicksPerSlice, IdleGameCrowd.ANormalGame);
        _away?.Dispose();
        _away = load;
        _catchUp = new CatchUp(load.World, TicksAway, CatchUp.TicksPerSlice);
        _awayWorkers = new WorkerBytes(_jobs, ThreadCount);

        var catchUp = _catchUp;
        return _ => catchUp.RunOneSlice();
    }

    // A pass of its own for every start, as every world scenario has: the game's content is loaded and its
    // hundred thousand workshops are founded in the start, so the first measured tick costs what the last one
    // does. The pass before this one goes now and the last one on dispose, because a load holds a metric
    // sampler's meters and a log's thread until it is disposed.
    private Action<long> StartTheGame(TimeProvider time)
    {
        var load = new IdleGameLoad(
            time, _jobs, ThreadCount, RingCapacity, MeasuredTicks, IdleGameCrowd.TheLargeSave);
        _game?.Dispose();
        _game = load;

        // One reading of the pool for every pass, made after the founding tick, so the threads it meets are
        // the threads that will run the measured ticks.
        _workers = new WorkerBytes(_jobs, ThreadCount);

        return _ => load.RunTick();
    }
}
