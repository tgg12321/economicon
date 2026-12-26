// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a client asks when it does not know what a served world's modules let it run. The commands themselves
/// are asked by their own names, out of the one registry the serve answers from (<see cref="Registry"/>).
/// </summary>
internal sealed partial class ServedWorld
{
    // The console commands alone, not the whole registry: the control API's own methods are listed by econ
    // call with no world to ask, and which modules a world has is what only the world knows.
    private void TheConsoleCommands(in ControlRequest request, Utf8JsonWriter result)
    {
        var world = _run.World;
        var limit = TheLimitAsked(request, ServedArguments.CommandsInThePage);
        var from = long.Clamp(
            TheStartAsked(request, ServedArguments.CommandToStartAt, 0), 0, world.ConsoleCommandCount);
        var count = (int)long.Min(limit, world.ConsoleCommandCount - from);

        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteNumber("total"u8, world.ConsoleCommandCount);
        result.WriteNumber("from"u8, from);
        result.WriteStartArray("commands"u8);
        for (var at = (int)from; at < from + count; at++)
        {
            JsonSerializer.Serialize(
                result, world.GetConsoleCommand(at).Declares, EconJsonContext.Default.ConsoleEntry);
        }

        result.WriteEndArray();
        if (from + count < world.ConsoleCommandCount)
        {
            result.WriteNumber("next"u8, from + count);
        }
        else
        {
            result.WriteNull("next"u8);
        }

        result.WriteEndObject();
    }
}
