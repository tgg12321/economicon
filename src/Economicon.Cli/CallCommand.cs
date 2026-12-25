// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ call &lt;method&gt;</c>: finds a world an <c>econ serve</c> is holding, asks it one
/// thing and prints the response as the host wrote it. This is how an agent drives a world from a shell
/// (.claude/rules/visibility.md). <see cref="Program"/> dispatches to it.
/// </summary>
internal static partial class CallCommand
{
    internal static int Run(string[] options, TextWriter output, TextWriter error)
    {
        if (CallOptions.Parse(options) is not { } asked)
        {
            error.WriteLine($"Usage: {Verbs.Call.Usage}. Got: econ call {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        // The list is this binary's own, so it is an answer with nothing being served. A name it does not hold
        // may still be a console command of the served world's modules, which only that world can say.
        if (asked.Method.Length == 0)
        {
            if (asked.Arguments.Count > 0)
            {
                error.WriteLine(
                    $"'--{asked.Arguments[0].Name}' is an argument of a method, and no method was named. "
                        + $"Usage: {Verbs.Call.Usage}.");
                return ExitCode.UsageError;
            }

            return ListTheMethods(asked.Json, output);
        }

        if (ServedMethods.Named(asked.Method) is not { } method)
        {
            return AskAModulesCommand(asked, output, error);
        }

        if (!TheRequestsArguments(method, asked.Arguments, error, out var arguments)
            || NamesARunFolderThatIsNotThere(asked, error))
        {
            return ExitCode.UsageError;
        }

        if (TheRunFolder(asked, error) is not { } folder
            || TheWorldServedOutOf(folder, error) is not { } served)
        {
            return ExitCode.EngineError;
        }

        return AskIt(folder, served, method.Name, arguments, output, error);
    }

    // A run folder that was named and is not there is a mistake in the command line; every other way of
    // finding no world is a world that is not being served.
    private static bool NamesARunFolderThatIsNotThere(CallOptions asked, TextWriter error)
    {
        if (asked.Run is not { } named || Directory.Exists(named))
        {
            return false;
        }

        error.WriteLine($"There is no run folder at '{named}'.");
        return true;
    }

    private static int ListTheMethods(bool asJson, TextWriter output)
    {
        if (asJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(MethodListing.OfTheControlApi(), EconJsonContext.Default.MethodListing));
            return ExitCode.Ok;
        }

        foreach (var method in ServedMethods.All)
        {
            output.WriteLine($"{method.Name,-18} takes {WhatItTakes(method)}");
            output.WriteLine($"  {method.Means}");
            foreach (var argument in method.Takes)
            {
                output.WriteLine($"  --{argument.Name} <{argument.Kind}>: {argument.Means}");
            }
        }

        return ExitCode.Ok;
    }

    private static string WhatItTakes(ConsoleEntry method) =>
        method.Takes.Count == 0
            ? "nothing"
            : string.Join(", ", method.Takes.Select(argument => argument.Optional
                ? $"[--{argument.Name}]"
                : $"--{argument.Name}"));

    // Writes the params of the request to send out of what the command line gave, against what the method
    // declares it takes, so a request only reaches a world when it is one that world can answer. False, with
    // what was wrong on the error stream, where the command line did not give the method what it takes.
    private static bool TheRequestsArguments(
        ConsoleEntry method,
        IReadOnlyList<(string Name, string Value)> given,
        TextWriter error,
        out string? arguments)
    {
        arguments = null;
        foreach (var (name, _) in given)
        {
            if (!method.Takes.Any(argument => string.Equals(argument.Name, name, StringComparison.Ordinal)))
            {
                error.WriteLine(
                    $"'{method.Name}' does not take '--{name}'; it takes {WhatItTakes(method)}. "
                        + $"Usage: {Verbs.Call.Usage}.");
                return false;
            }
        }

        if (method.Takes.Count == 0)
        {
            return true;
        }

        var written = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(written);
        writer.WriteStartObject();
        foreach (var argument in method.Takes)
        {
            if (TheValueGivenFor(argument, given) is not { } value)
            {
                if (argument.Optional)
                {
                    continue;
                }

                error.WriteLine(
                    $"'{method.Name}' needs '--{argument.Name}': {argument.Means} Usage: {Verbs.Call.Usage}.");
                return false;
            }

            if (!WriteTheValue(writer, method, argument, value, error))
            {
                return false;
            }
        }

        writer.WriteEndObject();
        writer.Flush();
        arguments = Encoding.UTF8.GetString(written.WrittenSpan);
        return true;
    }

    private static string? TheValueGivenFor(
        ConsoleArgument argument, IReadOnlyList<(string Name, string Value)> given)
    {
        foreach (var (name, value) in given)
        {
            if (string.Equals(name, argument.Name, StringComparison.Ordinal))
            {
                return value;
            }
        }

        return null;
    }

    private static bool WriteTheValue(
        Utf8JsonWriter writer, ConsoleEntry method, ConsoleArgument argument, string value, TextWriter error)
    {
        if (argument.Kind == ConsoleArgumentKind.Text)
        {
            writer.WriteString(argument.Name, value);
            return true;
        }

        if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
        {
            error.WriteLine(
                $"'{method.Name}' was not asked: '--{argument.Name}' takes a whole number, and '{value}' is not one.");
            return false;
        }

        writer.WriteNumber(argument.Name, number);
        return true;
    }

    private static int AskIt(
        string folder,
        ConnectionFile served,
        string method,
        string? arguments,
        TextWriter output,
        TextWriter error)
    {
        string response;
        try
        {
            using var client = ControlClient.ConnectTo(served.Endpoint, served.Token);
            response = client.Call(method, arguments: arguments);
        }
        catch (IOException cannotBeReached)
        {
            error.WriteLine($"Cannot call the world served out of '{folder}': {cannotBeReached.Message}");
            return ExitCode.EngineError;
        }

        JsonAnswer.Write(output, response);
        return TheAnswersCode(method, response, error);
    }

    // A response carrying an error is an answer, not a failure of the call: the shell is told what went
    // wrong as well, because what a verb prints to its output is the JSON a tool reads.
    private static int TheAnswersCode(string method, string response, TextWriter error)
    {
        using var answer = JsonDocument.Parse(response);
        if (!answer.RootElement.TryGetProperty("error", out var refused))
        {
            return ExitCode.Ok;
        }

        var code = refused.GetProperty("code").GetInt32();
        var said = refused.GetProperty("message").GetString();
        error.WriteLine(FormattableString.Invariant($"The world refused '{method}' ({code}): {said}"));
        return ExitCode.EngineError;
    }

    private static string TheFileIn(string runFolder) => Path.Combine(runFolder, ConnectionFile.Name);

    private static ConnectionFile? TheWorldServedOutOf(string folder, TextWriter error)
    {
        ConnectionFile? served;
        try
        {
            served = ConnectionFile.ReadFrom(folder);
        }
        catch (JsonException notTheFormat)
        {
            error.WriteLine($"'{TheFileIn(folder)}' cannot be read: {notTheFormat.Message}");
            return null;
        }

        if (served is null)
        {
            error.WriteLine($"No world is being served out of '{folder}'.");
            return null;
        }

        if (served.FormatVersion != ConnectionFile.Format)
        {
            error.WriteLine(FormattableString.Invariant(
                $"'{TheFileIn(folder)}' names format {served.FormatVersion}; this binary speaks {ConnectionFile.Format}."));
            return null;
        }

        return served;
    }

    private static string? TheRunFolder(CallOptions asked, TextWriter error)
    {
        if (asked.Run is { } named)
        {
            return named;
        }

        var newest = ConnectionFile.NewestServedIn(asked.RunsFolder);
        if (newest is null)
        {
            error.WriteLine($"No world is being served out of any run in '{asked.RunsFolder}'.");
        }

        return newest;
    }
}
