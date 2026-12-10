// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a benchmark scenario that ran a world hands its report: every system of the world in run order, each
/// with its ID, its phase and the times of the ticks the world still holds
/// (<see cref="BenchmarkScenario.Systems"/>). Every world scenario reports through this one path - the
/// engine's and a mod's - so the numbers of any two of them mean the same thing.
/// </summary>
public static class WorldSystemTimes
{
    /// <summary>
    /// The systems of <paramref name="world"/> in the order its ticks run them, with the times it holds for
    /// each. Read once after a pass and never per tick: it makes one array per system.
    /// </summary>
    public static ScenarioSystemTimes[] Of(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        var systems = new ScenarioSystemTimes[world.SystemCount];
        for (var order = 0; order < systems.Length; order++)
        {
            var times = new long[world.TimedTickCount];
            for (var tick = 0; tick < times.Length; tick++)
            {
                times[tick] = world.GetSystemTime(order, tick);
            }

            systems[order] = new ScenarioSystemTimes(
                world.GetSystem(order).ToString(), world.GetPhase(order).ToString(), times);
        }

        return systems;
    }

    /// <summary>
    /// The systems of <paramref name="worlds"/> in the order their ticks run them, each tick's time added up
    /// over every world: what a scenario whose tick advances several worlds reports, since one tick of it is
    /// every world advanced and what a system cost that tick is what it cost in all of them. Read once after
    /// a pass and never per tick: it makes one array per system.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// No world at all, or the worlds do not run the same systems in the same order over the same ticks, so a
    /// sum of theirs would be a number of two different systems.
    /// </exception>
    public static ScenarioSystemTimes[] Over(IReadOnlyList<World> worlds)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        if (worlds.Count == 0)
        {
            throw new ArgumentException("There is no world to read the systems of.", nameof(worlds));
        }

        var first = Of(worlds[0]);
        var summed = new long[first.Length][];
        for (var system = 0; system < first.Length; system++)
        {
            summed[system] = first[system].Timestamps.ToArray();
        }

        for (var world = 1; world < worlds.Count; world++)
        {
            var times = Of(worlds[world]);
            if (WhyTheyDoNotLineUp(first, times) is { } difference)
            {
                throw new ArgumentException(
                    $"The worlds do not line up ({difference}), so their times cannot be added up.",
                    nameof(worlds));
            }

            Add(times, summed);
        }

        var over = new ScenarioSystemTimes[first.Length];
        for (var system = 0; system < over.Length; system++)
        {
            over[system] = new ScenarioSystemTimes(first[system].Id, first[system].Phase, summed[system]);
        }

        return over;
    }

    // Why the times of two worlds cannot be added up, or nothing where they can: a sum of a system of one
    // world and another system of the next would be a number of nothing, and so would a sum over worlds that
    // hold different ticks, which only a caller that advanced one of them on its own reaches.
    private static string? WhyTheyDoNotLineUp(ScenarioSystemTimes[] first, ScenarioSystemTimes[] other)
    {
        if (other.Length != first.Length)
        {
            return FormattableString.Invariant($"{first.Length} systems in the first, {other.Length} in another");
        }

        for (var system = 0; system < other.Length; system++)
        {
            if (!string.Equals(other[system].Id, first[system].Id, StringComparison.Ordinal))
            {
                return FormattableString.Invariant(
                    $"system {system} is '{first[system].Id}' in the first, '{other[system].Id}' in another");
            }

            if (other[system].Timestamps.Length != first[system].Timestamps.Length)
            {
                return FormattableString.Invariant(
                    $"{first[system].Timestamps.Length} ticks in the first, {other[system].Timestamps.Length} in another");
            }
        }

        return null;
    }

    // One world's times into the sums, system by system and tick by tick. The worlds line up: the caller
    // above has just checked them.
    private static void Add(ScenarioSystemTimes[] world, long[][] summed)
    {
        for (var system = 0; system < summed.Length; system++)
        {
            var times = world[system].Timestamps;
            var sums = summed[system];
            for (var tick = 0; tick < sums.Length; tick++)
            {
                sums[tick] += times[tick];
            }
        }
    }
}
