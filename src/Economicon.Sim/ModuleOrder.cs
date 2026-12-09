// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The one order a set of modules registers in: every module after the modules it depends on, and wherever
/// the dependencies leave a choice, the lower <see cref="NamespacedId"/> first. The order may not depend on
/// the order the modules were handed in, because a game adding a mod would otherwise reorder the engine's own
/// registration.
/// </summary>
internal static class ModuleOrder
{
    /// <summary>
    /// The modules in registration order.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// Two modules share an ID, a module depends on one that is not here, or the dependencies form a cycle.
    /// </exception>
    internal static IModule[] Of(IReadOnlyList<IModule> modules)
    {
        var ordered = ByIdWithNoDuplicates(modules, out var ids);
        var dependencies = DependencyIndices(ordered, ids);
        return InDependencyOrder(ordered, dependencies, ids);
    }

    // Sorted by ID first, so "the lowest ID that is ready" below is just "the first index that is ready", a
    // dependency resolves by binary search, and two modules sharing an ID land next to each other.
    private static IModule[] ByIdWithNoDuplicates(IReadOnlyList<IModule> modules, out NamespacedId[] ids)
    {
        var ordered = new IModule[modules.Count];
        ids = new NamespacedId[modules.Count];
        for (var i = 0; i < modules.Count; i++)
        {
            // A module list is a host's or a mod loader's, so it is checked here rather than trusted.
            ordered[i] = modules[i] ?? throw new WorldLoadException(
                FormattableString.Invariant($"The module at {i} of the world's modules is null."));
            ids[i] = ordered[i].Id;
        }

        Array.Sort(ids, ordered);
        for (var i = 1; i < ids.Length; i++)
        {
            if (ids[i] == ids[i - 1])
            {
                throw new WorldLoadException($"Two modules have the module ID '{ids[i]}'.");
            }
        }

        return ordered;
    }

    private static int[][] DependencyIndices(IModule[] ordered, NamespacedId[] ids)
    {
        var dependencies = new int[ordered.Length][];
        for (var i = 0; i < ordered.Length; i++)
        {
            var declared = ordered[i].DependsOn;
            var resolved = new int[declared.Count];
            for (var d = 0; d < declared.Count; d++)
            {
                var at = Array.BinarySearch(ids, declared[d]);
                if (at < 0)
                {
                    throw new WorldLoadException(
                        $"Module '{ids[i]}' depends on module '{declared[d]}', which is not among the " +
                        "modules the world is built from.");
                }

                resolved[d] = at;
            }

            dependencies[i] = resolved;
        }

        return dependencies;
    }

    // Kahn's algorithm, taking the lowest ID among the modules whose dependencies have all registered: that
    // choice is what turns the many orders a dependency graph allows into one (work/m1-world-schedule/
    // progress.md, T1). The ready module is found by scanning the array rather than kept in a heap - modules
    // number in the tens, this runs once per world, and a scan over an array in ID order needs no ordered
    // collection that the determinism rule would question.
    private static IModule[] InDependencyOrder(IModule[] ordered, int[][] dependencies, NamespacedId[] ids)
    {
        var order = new IModule[ordered.Length];
        var registered = new bool[ordered.Length];
        for (var n = 0; n < order.Length; n++)
        {
            var next = LowestReady(dependencies, registered);
            if (next < 0)
            {
                throw new WorldLoadException(
                    $"Modules form a dependency cycle: {CycleAmong(dependencies, registered, ids)}.");
            }

            order[n] = ordered[next];
            registered[next] = true;
        }

        return order;
    }

    private static int LowestReady(int[][] dependencies, bool[] registered)
    {
        for (var i = 0; i < registered.Length; i++)
        {
            if (!registered[i] && AllRegistered(dependencies[i], registered))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool AllRegistered(int[] dependencies, bool[] registered)
    {
        foreach (var dependency in dependencies)
        {
            if (!registered[dependency])
            {
                return false;
            }
        }

        return true;
    }

    // Every module left is waiting on another one that is left, so walking from the lowest of them along its
    // lowest unregistered dependency always reaches a module already on the walk: that repeat is the cycle.
    private static string CycleAmong(int[][] dependencies, bool[] registered, NamespacedId[] ids)
    {
        var onWalk = new bool[registered.Length];
        var walk = new List<int>();
        var at = Array.IndexOf(registered, false);
        while (!onWalk[at])
        {
            onWalk[at] = true;
            walk.Add(at);
            at = LowestUnregisteredDependency(dependencies[at], registered);
        }

        var cycle = new List<string>();
        for (var i = walk.IndexOf(at); i < walk.Count; i++)
        {
            cycle.Add($"'{ids[walk[i]]}'");
        }

        cycle.Add($"'{ids[at]}'");
        return string.Join(" depends on ", cycle);
    }

    private static int LowestUnregisteredDependency(int[] dependencies, bool[] registered)
    {
        var lowest = int.MaxValue;
        foreach (var dependency in dependencies)
        {
            if (!registered[dependency] && dependency < lowest)
            {
                lowest = dependency;
            }
        }

        return lowest;
    }
}
