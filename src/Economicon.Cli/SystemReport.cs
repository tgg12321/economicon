// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a report says about one system of a scenario that ran a world: its ID, the phase of the tick it ran
/// in, and the median, 99th percentile and maximum of its own measured ticks. The three numbers are taken by
/// the rule a tick's are taken by (<see cref="ScenarioMeasurement.AtPercent"/>), so a system's numbers and
/// its scenario's mean the same thing.
/// </summary>
internal sealed record SystemReport(
    string System,
    string Phase,
    long MedianNanoseconds,
    long Percentile99Nanoseconds,
    long MaximumNanoseconds)
{
    /// <summary>
    /// How many systems the text report names: enough to show where a tick went, few enough that a world of
    /// two hundred systems still reports in one line. The JSON carries every one of them.
    /// </summary>
    private const int Slowest = 3;

    /// <summary>
    /// Every system the scenario ran, in the order it ran them, from the raw times it kept.
    /// <paramref name="timestampFrequency"/> is the clock's, the same one the scenario's own times came in.
    /// </summary>
    public static List<SystemReport> Of(IReadOnlyList<ScenarioSystemTimes> systems, long timestampFrequency)
    {
        var reports = new List<SystemReport>(systems.Count);
        foreach (var system in systems)
        {
            reports.Add(Of(system, timestampFrequency));
        }

        return reports;
    }

    /// <summary>
    /// The one line the text report gives a scenario's systems: how many there were, and the slowest few by
    /// median, slowest first.
    /// </summary>
    public static string TheLineOf(IReadOnlyList<SystemReport> systems)
    {
        var slowest = new List<SystemReport>(systems);

        // By median, slowest first, and by ID where two systems took the same time: a sort of a list is not
        // stable, so without the second rule two runs of one pass could name different systems here.
        slowest.Sort(static (left, right) =>
        {
            var byMedian = right.MedianNanoseconds.CompareTo(left.MedianNanoseconds);
            return byMedian == 0 ? string.CompareOrdinal(left.System, right.System) : byMedian;
        });
        var names = slowest.Count < Slowest ? slowest.Count : Slowest;
        var named = new List<string>(names);
        for (var at = 0; at < names; at++)
        {
            var system = slowest[at];
            named.Add($"{system.System} ({system.Phase}) {system.MedianNanoseconds} ns");
        }

        return $"systems {systems.Count}, slowest by median: {string.Join(", ", named)}";
    }

    private static SystemReport Of(ScenarioSystemTimes system, long timestampFrequency)
    {
        var times = system.Timestamps.ToArray();
        for (var tick = 0; tick < times.Length; tick++)
        {
            times[tick] = ScenarioMeasurement.Nanoseconds(times[tick], timestampFrequency);
        }

        Array.Sort(times);

        // A world that never ran holds no time for its systems, and nothing is the median of nothing.
        return times.Length == 0
            ? new SystemReport(system.Id, system.Phase, 0, 0, 0)
            : new SystemReport(
                system.Id,
                system.Phase,
                ScenarioMeasurement.AtPercent(times, 50),
                ScenarioMeasurement.AtPercent(times, 99),
                times[^1]);
    }
}
