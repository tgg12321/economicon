// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Core;

/// <summary>
/// Reads the arguments a request carries, on the host thread, against what the entry declares it takes
/// (<see cref="ConsoleEntry.Takes"/>). A request is external data: anything that is not the argument the
/// entry asked for is refused with what was wrong with it, and the world is not touched. A module's own
/// console command reads what it was given through this as the engine's own methods do, so one typed line
/// and one control request are read the same way whichever side holds the code that runs them.
/// </summary>
public static class ControlArguments
{
    /// <summary>The whole number this argument carries.</summary>
    /// <exception cref="InvalidOperationException">The request carries no such argument, or not a whole number.</exception>
    public static long WholeNumber(in ControlRequest request, ConsoleArgument argument) =>
        WholeNumberOrNone(request, argument) ?? throw NoneGiven(argument);

    /// <summary>The whole number this argument carries, or null where the request leaves it out.</summary>
    /// <exception cref="InvalidOperationException">The request carries the argument, but not as a whole number.</exception>
    public static long? WholeNumberOrNone(in ControlRequest request, ConsoleArgument argument)
    {
        if (!TryMoveToTheValueOf(request, argument, out var reader))
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt64(out var number))
        {
            throw NotWhatItTakes(argument, "a whole number");
        }

        return number;
    }

    /// <summary>Whether the request carries this argument at all, whatever its value.</summary>
    public static bool Carries(in ControlRequest request, ConsoleArgument argument) =>
        TryMoveToTheValueOf(request, argument, out _);

    /// <summary>The text this argument carries.</summary>
    /// <exception cref="InvalidOperationException">The request carries no such argument, or not text.</exception>
    public static string Text(in ControlRequest request, ConsoleArgument argument)
    {
        if (!TryMoveToTheValueOf(request, argument, out var reader))
        {
            throw NoneGiven(argument);
        }

        return reader.TokenType == JsonTokenType.String
            ? reader.GetString()!
            : throw NotWhatItTakes(argument, "text");
    }

    // Leaves the reader on the value of the named argument, or answers false where the request does not carry
    // it: params that are nothing at all, or are not an object, carry no argument either. The params of a
    // request are a small object written by hand or by econ call, so reading it through once per argument
    // costs nothing worth saving.
    private static bool TryMoveToTheValueOf(
        in ControlRequest request,
        ConsoleArgument argument,
        out Utf8JsonReader reader)
    {
        reader = new Utf8JsonReader(request.Arguments.Span);
        if (request.Arguments.IsEmpty || !reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return false;
        }

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var itIsTheOne = reader.ValueTextEquals(argument.Name);
            reader.Read();
            if (itIsTheOne)
            {
                return true;
            }

            reader.Skip();
        }

        return false;
    }

    private static InvalidOperationException NoneGiven(ConsoleArgument argument) =>
        new($"the request carries no '{argument.Name}'. {argument.Means}");

    private static InvalidOperationException NotWhatItTakes(ConsoleArgument argument, string kind) =>
        new($"the request's '{argument.Name}' is not {kind}. {argument.Means}");
}
