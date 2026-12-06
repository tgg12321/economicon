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
        if (!PackName.IsPackName(name))
        {
            throw new ArgumentException($"Benchmark scenario '{name}' must be named 'pack:name'.", nameof(name));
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

    /// <summary>Makes the scenario new for one pass and returns its tick.</summary>
    public Action<long> Start(TimeProvider time) => _start(time);
}
