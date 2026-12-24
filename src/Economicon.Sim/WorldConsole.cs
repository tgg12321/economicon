// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The console commands the modules of a world registered: the one registry a console, the CLI and a control
/// client all ask through (design section 9). They are kept in registration order, which is the modules'
/// dependency order and so the same list in every process.
/// </summary>
internal sealed class WorldConsole
{
    private readonly List<(ConsoleCommandDeclaration Command, NamespacedId Module)> _registered = [];

    internal int Count => _registered.Count;

    /// <summary>Takes one console command of <paramref name="module"/>.</summary>
    /// <exception cref="ArgumentException">
    /// Another module already registered a console command under that ID. Thrown out of
    /// <see cref="IModule.Register"/>, it fails the load naming the module that registered second.
    /// </exception>
    internal void Add(ConsoleCommandDeclaration command, NamespacedId module)
    {
        foreach (var (registered, by) in _registered)
        {
            if (registered.Id == command.Id)
            {
                throw new ArgumentException(
                    $"Module '{by}' already registered the console command '{command.Id}': two commands "
                    + "cannot share one name, or which of them answers would depend on the load order.",
                    nameof(command));
            }
        }

        _registered.Add((command, module));
    }

    /// <summary>The <paramref name="order"/>th command registered, as a host reads it back.</summary>
    internal RegisteredConsoleCommand At(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, _registered.Count);
        var command = _registered[order].Command;
        return new RegisteredConsoleCommand(command.Id, command.Means);
    }

    /// <summary>What the command <paramref name="id"/> answers when it is asked with <paramref name="argument"/>.</summary>
    /// <exception cref="ArgumentException">No module of the world registered a console command under that ID.</exception>
    internal ConsoleAnswer Ask(NamespacedId id, string argument)
    {
        foreach (var (registered, _) in _registered)
        {
            if (registered.Id == id)
            {
                return registered.Answer(argument);
            }
        }

        throw new ArgumentException(
            $"No module of this world registered a console command '{id}'.", nameof(id));
    }
}
