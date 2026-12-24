// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// Everything that may be run against one run, in one list: the control API methods the host answers and the
/// console commands the modules of its world registered (work/m5-devtools-console/goal.md,
/// <i>One registry</i>). A console and a control client are both told about them out of this, so neither can
/// offer what the other does not, and nothing has to be declared twice to reach both.
/// </summary>
public sealed class ConsoleRegistry
{
    private readonly ConsoleEntry[] _inNameOrder;

    /// <summary>
    /// The registry of a run: <paramref name="methods"/> are what a control client may ask this host, and
    /// the console commands of <paramref name="world"/> are what its modules registered.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A module of <paramref name="world"/> registered a console command named like one of
    /// <paramref name="methods"/>, which no run can offer: running that name would reach whichever of the two
    /// the registry happened to hold first.
    /// </exception>
    public ConsoleRegistry(IReadOnlyList<ConsoleEntry> methods, World world)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(world);

        var entries = new ConsoleEntry[methods.Count + world.ConsoleCommandCount];
        for (var i = 0; i < methods.Count; i++)
        {
            entries[i] = methods[i];
        }

        for (var i = 0; i < world.ConsoleCommandCount; i++)
        {
            entries[methods.Count + i] = world.GetConsoleCommand(i);
        }

        var names = new string[entries.Length];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = entries[i].Name;
        }

        // One ordinal order over both sides, so what a console lists and what a client is told never depends
        // on which side an entry came from (the visibility rule: no hash-table order in an answer). Sorted
        // also puts a name the two sides share next to itself.
        Array.Sort(names, entries, StringComparer.Ordinal);
        if (ANameTwoSidesHold(names) is { } shared)
        {
            throw new ArgumentException(
                $"A module of the world registered the console command '{shared}', which the control API of "
                + "this host already answers. Rename the module's command.",
                nameof(world));
        }

        _inNameOrder = entries;
    }

    /// <summary>
    /// What may be run against the run, in ordinal name order: each with the name it is run by, what running
    /// it does and the arguments it takes.
    /// </summary>
    public IReadOnlyList<ConsoleEntry> Entries => _inNameOrder;

    // The name the two sides share, or null where every entry has its own. The names are sorted, so two of
    // one name are next to each other.
    private static string? ANameTwoSidesHold(string[] names)
    {
        for (var i = 1; i < names.Length; i++)
        {
            if (string.Equals(names[i], names[i - 1], StringComparison.Ordinal))
            {
                return names[i];
            }
        }

        return null;
    }
}
