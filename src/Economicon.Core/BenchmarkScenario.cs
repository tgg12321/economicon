// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// A benchmark scenario for <c>econ bench</c>: a tick to run a stated number of times after a stated warm-up,
/// under a name of the form <c>pack:name</c> and with a budget of its own. The engine's scenarios and a mod's
/// are declared the same way.
/// </summary>
public sealed class BenchmarkScenario
{
    private readonly Func<TimeProvider, Action<long>> _start;

    /// <summary>Declares a scenario; nothing runs until it is started.</summary>
    /// <param name="name">The scenario's name, <c>pack:name</c>.</param>
    /// <param name="warmUpTicks">Ticks run before the measured ones and not measured.</param>
    /// <param name="measuredTicks">Ticks whose time and allocation are measured.</param>
    /// <param name="budget">What a measured tick may cost.</param>
    /// <param name="start">
    /// Makes the scenario new for one pass and returns its tick, which is handed the tick's number from 0 for
    /// the first warm-up tick. It is handed the host's clock, the only one a scenario may read: a profiler it
    /// makes takes that clock.
    /// </param>
    public BenchmarkScenario(
        string name, int warmUpTicks, int measuredTicks, TickBudget budget, Func<TimeProvider, Action<long>> start)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(start);
        // The one rule the engine has for a name a pack brings (NamespacedId), so a scenario's name is an ID
        // like any other and a mod reads the same reason the engine would.
        var reason = NamespacedId.ReasonItIsNotAnId(name);
        if (reason is not null)
        {
            throw new ArgumentException(
                $"Benchmark scenario '{name}' must be named 'pack:name': {reason}.", nameof(name));
        }

        // The median of no tick is no number.
        ArgumentOutOfRangeException.ThrowIfNegative(warmUpTicks);
        ArgumentOutOfRangeException.ThrowIfLessThan(measuredTicks, 1);

        Name = name;
        WarmUpTicks = warmUpTicks;
        MeasuredTicks = measuredTicks;
        Budget = budget;
        _start = start;
    }

    public string Name { get; }

    public int WarmUpTicks { get; }

    public int MeasuredTicks { get; }

    public TickBudget Budget { get; }

    /// <summary>
    /// What the latest pass of the scenario produced, as text for the report: the sum a measured loop left
    /// behind, say, which says the ticks really ran and nothing in them was elided. <c>econ bench</c> reads it
    /// once, after the pass, so nothing it does is measured. None when the scenario says nothing beyond its
    /// times, which is the default. A <see cref="Fixed64"/> goes in it as its own decimal text.
    /// </summary>
    public Func<string>? Produced { get; init; }

    /// <summary>
    /// The bytes the latest pass's ticks have allocated so far on threads other than the one that runs them.
    /// A thread's count can be read by that thread alone, so a scenario whose tick hands work to a job
    /// scheduler counts its workers' bytes itself. <c>econ bench</c> reads this before and after the measured
    /// ticks and holds the difference, with the tick thread's own bytes, to the zero-byte rule. None when the
    /// tick runs on its own thread alone, which is the default.
    /// </summary>
    public Func<long>? AllocatedOnOtherThreads { get; init; }

    /// <summary>
    /// The parallel work the scenario's tick does, for the report to carry beside its times. None when the
    /// scenario says nothing about it, which is the default.
    /// </summary>
    public ParallelWork? ParallelWork { get; init; }

    /// <summary>
    /// A limit on the scenario's median as a share of another scenario's, measured earlier in the same pass.
    /// None when the scenario's own budget is its only limit, which is the default.
    /// </summary>
    public MedianLimit? MedianLimit { get; init; }

    /// <summary>
    /// Whole numbers the latest pass left behind, each under a name the scenario gives it: how often
    /// something happened that the times do not show, such as how many times a store was hashed. Each is a
    /// field of its own in the report, a number where <see cref="Produced"/> is text. <c>econ bench</c> reads
    /// it once, after the pass, so nothing it does is measured. None when the scenario counts nothing, which
    /// is the default.
    /// </summary>
    public Func<IReadOnlyDictionary<string, long>>? Counts { get; init; }

    /// <summary>
    /// What each system of the world the latest pass ran took, tick by tick, in the clock's own units.
    /// <c>econ bench</c> reads it once after the pass, as it reads <see cref="Produced"/>, so nothing it does
    /// is measured, and takes the numbers it reports from the raw times itself. None for a scenario that runs
    /// no world, which is the default; a scenario that runs one answers with <c>WorldSystemTimes.Of</c>
    /// (Economicon.Sim), whether it is the engine's or a mod's.
    /// </summary>
    public Func<IReadOnlyList<ScenarioSystemTimes>>? Systems { get; init; }

    /// <summary>
    /// What the world the latest pass ran held when the pass ended, as hashes: its final state hash and each
    /// store's hash. <c>econ bench</c> reads it once after the pass, as it reads <see cref="Produced"/>, so
    /// nothing it does is measured. None for a scenario that runs no world, which is the default; a scenario
    /// that runs one answers with <c>WorldStateHashes.Of</c> (Economicon.Sim), whether it is the engine's or
    /// a mod's.
    /// </summary>
    public Func<ScenarioStateHashes>? StateHashes { get; init; }

    /// <summary>Makes the scenario new for one pass and returns its tick.</summary>
    public Action<long> Start(TimeProvider time) => _start(time);
}
