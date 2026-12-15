// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// Reads the arguments a request carries, on the host thread, against what the method declares it takes
/// (<see cref="ServedMethod.Takes"/>). A request is external data: anything that is not the argument the
/// method asked for is refused with what was wrong with it, and the world is not touched.
/// </summary>
internal static class ControlArguments
{
    /// <summary>The whole number this argument carries.</summary>
    /// <exception cref="InvalidOperationException">The request carries no such argument, or not a whole number.</exception>
    public static long WholeNumber(in ControlRequest request, ServedArgument argument)
    {
        var reader = TheArgumentsOf(request, argument);
        MoveToTheValueOf(ref reader, argument);
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt64(out var number))
        {
            throw NotWhatItTakes(argument, "a whole number");
        }

        return number;
    }

    /// <summary>The text this argument carries.</summary>
    /// <exception cref="InvalidOperationException">The request carries no such argument, or not text.</exception>
    public static string Text(in ControlRequest request, ServedArgument argument)
    {
        var reader = TheArgumentsOf(request, argument);
        MoveToTheValueOf(ref reader, argument);
        return reader.TokenType == JsonTokenType.String
            ? reader.GetString()!
            : throw NotWhatItTakes(argument, "text");
    }

    // A request that carries no params at all reads as nothing, which a reader refuses to start on: it is
    // the same mistake as params that leave the argument out, and is answered the same way.
    private static Utf8JsonReader TheArgumentsOf(in ControlRequest request, ServedArgument argument) =>
        request.Arguments.IsEmpty ? throw NoneGiven(argument) : new Utf8JsonReader(request.Arguments.Span);

    // Leaves the reader on the value of the named argument. The params of a request are a small object
    // written by hand or by econ call, so reading it through once per argument costs nothing worth saving.
    private static void MoveToTheValueOf(ref Utf8JsonReader reader, ServedArgument argument)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            throw NoneGiven(argument);
        }

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var itIsTheOne = reader.ValueTextEquals(argument.Name);
            reader.Read();
            if (itIsTheOne)
            {
                return;
            }

            reader.Skip();
        }

        throw NoneGiven(argument);
    }

    private static InvalidOperationException NoneGiven(ServedArgument argument) =>
        new($"the request carries no '{argument.Name}'. {argument.Means}");

    private static InvalidOperationException NotWhatItTakes(ServedArgument argument, string kind) =>
        new($"the request's '{argument.Name}' is not {kind}. {argument.Means}");
}
