// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// What a control client asks of the console commands of a served world: the registry a module registers its
/// own commands in, reached from outside the process the world runs in while no game has a console of its
/// own (design section 9, one command registry for the console and the CLI).
/// </summary>
internal sealed partial class ServedWorld
{
    // How a mod's own command is reached while no game has a console of its own: the module that registered
    // it answers, in its own words, and the world it answers about is the world as it stands between ticks.
    // A command this world has not got, and an argument its module refuses, come back as refusals naming the
    // command, because an answer a caller cannot tell from a reason is worse than no answer.
    private void AskTheConsole(in ControlRequest request, Utf8JsonWriter result)
    {
        var asked = ControlArguments.TextOrNone(request, ServedMethods.CommandToAsk);
        if (asked is null)
        {
            WriteTheConsoleCommands(result);
            return;
        }

        var command = new NamespacedId(asked);
        if (!WhatTheWorldRegistered.TheConsoleCommand(_run.World, command))
        {
            throw new InvalidOperationException(
                $"'{command}' is no console command of this world: it registers "
                + $"{WhatTheWorldRegistered.ItsConsoleCommands(_run.World, _run.PageSize)}.");
        }

        var argument = ControlArguments.TextOrNone(request, ServedMethods.ArgumentToAskWith) ?? string.Empty;
        var answer = _run.World.RunConsoleCommand(command, argument);
        if (answer.Refused)
        {
            throw new InvalidOperationException($"console command '{command}' refused '{argument}': {answer.Text}");
        }

        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteString("command"u8, command.ToString());
        result.WriteString("says"u8, answer.Text);
        result.WriteEndObject();
    }

    // What a caller asks for when it does not know what to ask for (the visibility rule): every console
    // command the world's modules registered, each with what asking for it does, bounded as every list a
    // verb prints is.
    private void WriteTheConsoleCommands(Utf8JsonWriter result)
    {
        var registered = _run.World.ConsoleCommandCount;
        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteNumber("count"u8, registered);
        result.WriteStartArray("commands"u8);
        for (var order = 0; order < int.Min(registered, _run.PageSize); order++)
        {
            var command = _run.World.GetConsoleCommand(order);
            result.WriteStartObject();
            result.WriteString("command"u8, command.Id.ToString());
            result.WriteString("means"u8, command.Means);
            result.WriteEndObject();
        }

        result.WriteEndArray();
        result.WriteEndObject();
    }
}
