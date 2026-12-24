// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

public sealed partial class ModuleBuilder
{
    /// <summary>
    /// Registers one of the module's console commands under <paramref name="id"/>: something a developer
    /// types into the in-game console, and a control client asks for by the same name, with the same
    /// arguments. This declares it - what it is called, what it does and what it takes - which is what the
    /// one list a console shows and a client is given holds (work/m5-devtools-console/goal.md,
    /// <i>One registry</i>).
    /// </summary>
    /// <param name="id">The command's stable identity, <c>pack:name</c>, which is the name it is run by.</param>
    /// <param name="means">What running it does, in one line, and what it answers.</param>
    /// <param name="takes">The arguments a run of it must carry, in the order they are printed in.</param>
    /// <exception cref="WorldLoadException">
    /// Another module of the world registered the same name, which fails the load once every module has
    /// registered, naming both.
    /// </exception>
    public void AddConsoleCommand(NamespacedId id, string means, params ReadOnlySpan<ConsoleArgument> takes)
    {
        ArgumentException.ThrowIfNullOrEmpty(means);
        _consoleCommands.Add(
            new ConsoleCommandRegistration(new ConsoleEntry(id.ToString(), takes.ToArray(), means), Module));
    }
}
