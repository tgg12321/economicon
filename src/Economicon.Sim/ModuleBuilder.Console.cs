// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// How a module adds its console commands: the questions a console, the CLI or a control client may ask the
/// world by name, which the module answers itself (design section 4.6).
/// </summary>
public sealed partial class ModuleBuilder
{
    /// <summary>
    /// Adds one of the module's console commands to the world being built: a question a console, the CLI or
    /// a control client may ask the world by name, which the module answers in its own words (design
    /// sections 4.6 and 9, one registry for the console and the CLI). It answers the world between ticks and
    /// changes nothing: a change goes through a command of the module's own, as every change does.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Another module already registered a console command under that ID. Thrown out of
    /// <see cref="IModule.Register"/>, it fails the load naming the module.
    /// </exception>
    public void AddConsoleCommand(ConsoleCommandDeclaration command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _console.Add(command, Module);
    }
}
