// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The idle game's benchmark suite, <c>idle</c>, and its one scenario <c>game-load</c>: a tick of the whole
/// sample game - founding, working, auto-selling, trading and reporting - over the hundred thousand workshops
/// the game's goal measures a tick at (work/m7-idle-rules/goal.md, *Performance*). A suite of its own, as the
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

    /// <summary>The scenario's full name, which <c>econ bench</c> reports it under.</summary>
    public const string GameLoadName = $"{Name}:game-load";

    /// <summary>
    /// How many threads the game's tick splits its workshops over: the eight the engine's full-size world
    /// scenarios are measured on (<see cref="EngineSuite.CoreLoadThreads"/>), so the two are read beside
    /// each other.
    /// </summary>
    public const int ThreadCount = EngineSuite.CoreLoadThreads;

    // The report's name for how many workshops stood through the pass, which says the pack opened the game
    // at the size the budget is a promise about.
    private const string WorkshopsStandingCountName = "workshopsStanding";

    // The scenario's size. A hundred warm-up ticks are well past the first ticks, where the work's chunk
    // buffers grow once to the shape every later tick finds them in (Workshops.Work), and 1,001 measured
    // ticks are the engine's core-load count: the goal asks for a thousand of them, and an odd count puts the
    // median on the middle tick rather than the lower of two.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 1_001;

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

    // The pool the game's tick hands its chunks to, which ends with the suite, as the engine suite's does.
    private readonly JobScheduler _jobs = new(ThreadCount);

    private IdleGameLoad? _game;
    private WorkerBytes? _workers;

    /// <summary>
    /// The suite's scenarios, in the order a pass runs them: the tick of the whole game first, then the drawn
    /// rows, because the tick needs no window and a drawn row owns SDL for the life of its pass
    /// (<see cref="DrawnScenarios"/>). Nothing of them runs until one starts.
    /// </summary>
    public BenchmarkScenario[] Scenarios() => [GameLoadScenario(), .. DrawnScenarios()];

    /// <summary>
    /// Closes the world of the latest pass, its log's thread and its sampler's meters, the window and device
    /// of the latest drawn pass, and the pool.
    /// </summary>
    public void Dispose()
    {
        _game?.Dispose();
        _drawn?.Dispose();
        _drawn = null;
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

    // 100,000 workshops cut into chunks of 1,024 over eight threads: the split the game's own work reports
    // (Workshops.Work, idle:workshops.chunks).
    private static ParallelWork TheWorkOfATick =>
        new(ThreadCount, IdleGameLoad.ChunkSize, ((IdleGameLoad.Workshops - 1) / IdleGameLoad.ChunkSize) + 1);

    private ScenarioStateHashes TheStateItLeft() =>
        WorldStateHashes.Of(
            _game?.World ?? throw new InvalidOperationException(
                "The scenario has not run, so its world has no hashes."));

    private Dictionary<string, long> HowManyStood() =>
        new(StringComparer.Ordinal) { [WorkshopsStandingCountName] = _game?.Standing ?? 0 };

    // A pass of its own for every start, as every world scenario has: the game's content is loaded and its
    // hundred thousand workshops are founded in the start, so the first measured tick costs what the last one
    // does. The pass before this one goes now and the last one on dispose, because a load holds a metric
    // sampler's meters and a log's thread until it is disposed.
    private Action<long> StartTheGame(TimeProvider time)
    {
        var load = new IdleGameLoad(time, _jobs, ThreadCount, RingCapacity, MeasuredTicks);
        _game?.Dispose();
        _game = load;

        // One reading of the pool for every pass, made after the founding tick, so the threads it meets are
        // the threads that will run the measured ticks.
        _workers = new WorkerBytes(_jobs, ThreadCount);

        return _ => load.RunTick();
    }
}
