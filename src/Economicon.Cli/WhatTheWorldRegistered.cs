// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What the modules of a world registered, looked up by the string ID an outside order names it by. Every
/// verb that takes an order from outside the engine - a scenario file's scripted commands, a control
/// client's request - checks it against this before the world is asked to carry it out, and says what the
/// world does register when it is not there.
/// </summary>
internal static class WhatTheWorldRegistered
{
    /// <summary>Whether a module of <paramref name="world"/> registered command type <paramref name="type"/>.</summary>
    public static bool TheCommandType(World world, NamespacedId type)
    {
        for (var order = 0; order < world.CommandTypeCount; order++)
        {
            if (world.GetCommandType(order) == type)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a module of <paramref name="world"/> registered the console command <paramref name="command"/>.</summary>
    public static bool TheConsoleCommand(World world, NamespacedId command)
    {
        for (var order = 0; order < world.ConsoleCommandCount; order++)
        {
            if (world.GetConsoleCommand(order).Id == command)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The tunable <paramref name="id"/> of <paramref name="world"/> as it stands, or null when no module of
    /// the world registered one by that ID.
    /// </summary>
    public static TunableSetting? TheTunable(World world, NamespacedId id)
    {
        for (var order = 0; order < world.TunableCount; order++)
        {
            var tunable = world.GetTunable(order);
            if (tunable.Id == id)
            {
                return tunable;
            }
        }

        return null;
    }

    /// <summary>The command types <paramref name="world"/> registered, as a page of at most <paramref name="pageSize"/>.</summary>
    public static string ItsCommandTypes(World world, int pageSize)
    {
        var listed = new List<string>(int.Min(pageSize, world.CommandTypeCount));
        for (var order = 0; order < world.CommandTypeCount && listed.Count < pageSize; order++)
        {
            listed.Add(world.GetCommandType(order).ToString());
        }

        return Page(listed, world.CommandTypeCount, pageSize);
    }

    /// <summary>The console commands <paramref name="world"/> registered, as a page of at most <paramref name="pageSize"/>.</summary>
    public static string ItsConsoleCommands(World world, int pageSize)
    {
        var listed = new List<string>(int.Min(pageSize, world.ConsoleCommandCount));
        for (var order = 0; order < world.ConsoleCommandCount && listed.Count < pageSize; order++)
        {
            listed.Add(world.GetConsoleCommand(order).Id.ToString());
        }

        return Page(listed, world.ConsoleCommandCount, pageSize);
    }

    /// <summary>The tunables <paramref name="world"/> registered, as a page of at most <paramref name="pageSize"/>.</summary>
    public static string ItsTunables(World world, int pageSize)
    {
        var listed = new List<string>(int.Min(pageSize, world.TunableCount));
        for (var order = 0; order < world.TunableCount && listed.Count < pageSize; order++)
        {
            listed.Add(world.GetTunable(order).Id.ToString());
        }

        return Page(listed, world.TunableCount, pageSize);
    }

    // Bounded, as every list a verb prints is (.claude/rules/visibility.md): a world of many of them names a
    // page and says how many there are in all.
    private static string Page(List<string> listed, int count, int pageSize)
    {
        var named = string.Join(", ", listed);
        return count <= pageSize
            ? named
            : FormattableString.Invariant($"{named} and {count - pageSize} more of {count}");
    }
}
