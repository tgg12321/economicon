// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The console commands of one world: what its modules registered, in ordinal name order, for the one list a
/// console shows and a control client is given (work/m5-devtools-console/goal.md, <i>One registry</i>).
/// </summary>
internal sealed class WorldConsoleCommands
{
    private readonly RunnableEntry[] _inNameOrder;

    private WorldConsoleCommands(RunnableEntry[] inNameOrder) => _inNameOrder = inNameOrder;

    internal int Count => _inNameOrder.Length;

    /// <summary>
    /// The console commands the modules registered, in ordinal name order whatever order they registered
    /// them in, so what a host lists never depends on the order it handed the modules in.
    /// </summary>
    /// <exception cref="WorldLoadException">Two modules registered one name.</exception>
    internal static WorldConsoleCommands Of(List<ConsoleCommandRegistration> registered)
    {
        var names = new string[registered.Count];
        var registrations = new ConsoleCommandRegistration[registered.Count];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = registered[i].Entry.Declares.Name;
            registrations[i] = registered[i];
        }

        // Sorted also puts two registrations of one name next to each other.
        Array.Sort(names, registrations, StringComparer.Ordinal);
        RefuseANameTwoModulesRegistered(names, registrations);

        var entries = new RunnableEntry[registrations.Length];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = registrations[i].Entry;
        }

        return new WorldConsoleCommands(entries);
    }

    /// <summary>The world's <paramref name="index"/>th console command, in that order.</summary>
    internal RunnableEntry EntryAt(int index) => _inNameOrder[index];

    private static void RefuseANameTwoModulesRegistered(
        string[] names, ConsoleCommandRegistration[] registrations)
    {
        for (var i = 1; i < names.Length; i++)
        {
            if (!string.Equals(names[i], names[i - 1], StringComparison.Ordinal))
            {
                continue;
            }

            // The two modules in ID order: equal names sort in either order, and what a host prints may not
            // depend on which module happened to register first.
            var left = registrations[i - 1].Module;
            var right = registrations[i].Module;
            throw new WorldLoadException(
                $"Two console commands have the name '{names[i]}': one from module "
                + $"'{(left <= right ? left : right)}' and one from module "
                + $"'{(left <= right ? right : left)}'.");
        }
    }
}
