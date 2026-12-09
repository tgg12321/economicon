// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The one order a set of systems runs in: the six phases in their fixed order, and within a phase every
/// before/after constraint satisfied with the lowest <see cref="NamespacedId"/> taken first wherever the
/// constraints leave a choice. The order may not depend on the order the modules or their systems arrived in,
/// or two players whose mods loaded in a different order would run different simulations.
/// </summary>
internal static class SystemOrder
{
    /// <summary>
    /// The run order, as indices into <paramref name="declared"/>, which is in system-ID order.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// A constraint names a system no module registered, the phase order contradicts a constraint, or the
    /// constraints of one phase form a cycle.
    /// </exception>
    internal static int[] Of(SystemRegistration[] declared, NamespacedId[] ids, SystemPhase[] phases)
    {
        var predecessors = Predecessors(declared, ids, phases);
        return InRunOrder(declared, ids, phases, predecessors);
    }

    // The constraints of one phase, as the systems that have to run before each system of it. A constraint
    // across phases needs no edge: the phase order either satisfies it already, which is allowed, or
    // contradicts it, which is a load error. Each system's predecessors are collected in the order they were
    // declared and read back in that order, so nothing here depends on a hash.
    private static List<int>[] Predecessors(
        SystemRegistration[] declared, NamespacedId[] ids, SystemPhase[] phases)
    {
        var predecessors = new List<int>[declared.Length];
        for (var i = 0; i < declared.Length; i++)
        {
            predecessors[i] = [];
        }

        for (var i = 0; i < declared.Length; i++)
        {
            var declaration = declared[i].Declaration;
            foreach (var after in declaration.After)
            {
                var target = TargetOf(after, i, declared, ids, phases, runsAfter: true);
                if (phases[target] == phases[i])
                {
                    predecessors[i].Add(target);
                }
            }

            foreach (var before in declaration.Before)
            {
                var target = TargetOf(before, i, declared, ids, phases, runsAfter: false);
                if (phases[target] == phases[i])
                {
                    predecessors[target].Add(i);
                }
            }
        }

        return predecessors;
    }

    private static int TargetOf(
        NamespacedId wanted,
        int asking,
        SystemRegistration[] declared,
        NamespacedId[] ids,
        SystemPhase[] phases,
        bool runsAfter)
    {
        var relation = runsAfter ? "after" : "before";
        var target = Array.BinarySearch(ids, wanted);
        if (target < 0)
        {
            throw new WorldLoadException(
                $"System {Named(declared, ids, asking)} must run {relation} system '{wanted}', which no " +
                "module registered.");
        }

        // The phase order is stronger than any constraint: a system cannot run before a phase that is over,
        // and asking it to is a mistake in the declaration, not something to satisfy as far as possible.
        var satisfied = runsAfter ? phases[target] < phases[asking] : phases[target] > phases[asking];
        if (phases[target] != phases[asking] && !satisfied)
        {
            throw new WorldLoadException(
                $"System {Named(declared, ids, asking)} in the {phases[asking]} phase must run {relation} " +
                $"system {Named(declared, ids, target)} in the {phases[target]} phase, which the phase order " +
                "makes impossible.");
        }

        return target;
    }

    // Kahn's algorithm per phase, taking the lowest system ID among the systems whose predecessors have all
    // run: that choice is what turns the many orders a constraint graph allows into one
    // (work/m1-world-schedule/progress.md, T3). The ready system is found by scanning the ID-ordered array
    // rather than kept in a heap - a phase holds tens of systems, this runs once per world, and a scan over
    // an array in ID order needs no ordered collection the determinism rule would question.
    private static int[] InRunOrder(
        SystemRegistration[] declared, NamespacedId[] ids, SystemPhase[] phases, List<int>[] predecessors)
    {
        var order = new int[declared.Length];
        var hasRun = new bool[declared.Length];
        var placed = 0;

        // The phases in their fixed order, which is the numeric order of the enum.
        for (var phase = SystemPhase.ApplyCommands; phase <= SystemPhase.Publish; phase++)
        {
            var remaining = CountIn(phase, phases);
            for (var n = 0; n < remaining; n++)
            {
                var next = LowestReady(phase, phases, predecessors, hasRun);
                if (next < 0)
                {
                    throw new WorldLoadException(
                        $"The systems of the {phase} phase form a cycle of before/after constraints: " +
                        $"{CycleAmong(phase, phases, predecessors, hasRun, declared, ids)}.");
                }

                order[placed] = next;
                placed++;
                hasRun[next] = true;
            }
        }

        return order;
    }

    private static int CountIn(SystemPhase phase, SystemPhase[] phases)
    {
        var count = 0;
        foreach (var of in phases)
        {
            if (of == phase)
            {
                count++;
            }
        }

        return count;
    }

    private static int LowestReady(
        SystemPhase phase, SystemPhase[] phases, List<int>[] predecessors, bool[] hasRun)
    {
        for (var i = 0; i < hasRun.Length; i++)
        {
            if (phases[i] == phase && !hasRun[i] && AllHaveRun(predecessors[i], hasRun))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool AllHaveRun(List<int> predecessors, bool[] hasRun)
    {
        foreach (var predecessor in predecessors)
        {
            if (!hasRun[predecessor])
            {
                return false;
            }
        }

        return true;
    }

    // No system of the phase is ready, so every one left is waiting on another one that is left. Walking
    // from the lowest of them along its lowest waited-on system therefore always reaches a system already on
    // the walk: that repeat is the cycle, and the walk from it is the cycle in order.
    private static string CycleAmong(
        SystemPhase phase,
        SystemPhase[] phases,
        List<int>[] predecessors,
        bool[] hasRun,
        SystemRegistration[] declared,
        NamespacedId[] ids)
    {
        var onWalk = new bool[hasRun.Length];
        var walk = new List<int>();
        var at = LowestLeft(phase, phases, hasRun);
        while (!onWalk[at])
        {
            onWalk[at] = true;
            walk.Add(at);
            at = LowestNotRun(predecessors[at], hasRun);
        }

        var cycle = new List<string>();
        for (var i = walk.IndexOf(at); i < walk.Count; i++)
        {
            cycle.Add(Named(declared, ids, walk[i]));
        }

        cycle.Add(Named(declared, ids, at));
        return string.Join(" runs after ", cycle);
    }

    private static int LowestLeft(SystemPhase phase, SystemPhase[] phases, bool[] hasRun)
    {
        for (var i = 0; i < hasRun.Length; i++)
        {
            if (phases[i] == phase && !hasRun[i])
            {
                return i;
            }
        }

        return -1;
    }

    private static int LowestNotRun(List<int> predecessors, bool[] hasRun)
    {
        var lowest = int.MaxValue;
        foreach (var predecessor in predecessors)
        {
            if (!hasRun[predecessor] && predecessor < lowest)
            {
                lowest = predecessor;
            }
        }

        return lowest;
    }

    private static string Named(SystemRegistration[] declared, NamespacedId[] ids, int at) =>
        $"'{ids[at]}' of module '{declared[at].Module}'";
}
