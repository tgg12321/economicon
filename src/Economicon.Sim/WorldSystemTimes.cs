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
}
