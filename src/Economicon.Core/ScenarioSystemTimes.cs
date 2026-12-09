// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// What one system of the world a benchmark scenario ran took, tick by tick: the system's ID, its phase and
/// the time it took on each tick the scenario still holds, in the units of the clock the host handed the
/// scenario (<see cref="BenchmarkScenario.Systems"/>). The raw times cross over and nothing else:
/// <c>econ bench</c> takes the median, the 99th percentile and the maximum from them by the same rule it
/// takes a tick's by, so one rule gives every number any report of this engine carries.
/// </summary>
public sealed class ScenarioSystemTimes
{
    private readonly long[] _timestamps;

    /// <summary>The times of one system of one pass.</summary>
    /// <param name="id">The system's stable ID, <c>pack:name</c>.</param>
    /// <param name="phase">The part of the tick the system ran in.</param>
    /// <param name="timestamps">
    /// What the system took on each tick held, oldest tick first, in the clock's own units. Held as it is
    /// rather than copied: a scenario makes it once after its pass and hands it over.
    /// </param>
    public ScenarioSystemTimes(string id, string phase, long[] timestamps)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(timestamps);
        Id = id;
        Phase = phase;
        _timestamps = timestamps;
    }

    /// <summary>The system's stable ID, <c>pack:name</c>.</summary>
    public string Id { get; }

    /// <summary>The part of the tick the system ran in.</summary>
    public string Phase { get; }

    /// <summary>What the system took on each tick held, oldest tick first, in the clock's own units.</summary>
    public ReadOnlySpan<long> Timestamps => _timestamps;
}
