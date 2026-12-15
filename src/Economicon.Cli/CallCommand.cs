// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ call &lt;method&gt;</c>: finds a world an <c>econ serve</c> is holding, asks it one
/// thing and prints the response as the host wrote it. This is how an agent drives a world from a shell
/// (.claude/rules/visibility.md). <see cref="Program"/> dispatches to it.
/// </summary>
internal static class CallCommand
{
    internal static int Run(string[] options, TextWriter output, TextWriter error)
    {
        if (CallOptions.Parse(options) is not { } asked)
        {
            error.WriteLine($"Usage: {Verbs.Call.Usage}. Got: econ call {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        // The list is this binary's own, so it is an answer with nothing being served, and a method it does
        // not name is a mistake in the command line rather than a request a world would refuse.
        if (asked.Method.Length == 0)
        {
            return ListTheMethods(asked.Json, output);
        }

        if (ServedMethods.Named(asked.Method) is null)
        {
            error.WriteLine(
                $"No served world answers '{asked.Method}'. The methods are: {string.Join(", ", ServedMethods.Names)}.");
            return ExitCode.UsageError;
        }

        // A run folder that was named and is not there is a mistake in the command line; every other way of
        // finding no world is a world that is not being served.
        if (asked.Run is { } named && !Directory.Exists(named))
        {
            error.WriteLine($"There is no run folder at '{named}'.");
            return ExitCode.UsageError;
        }

        if (TheRunFolder(asked, error) is not { } folder
            || TheWorldServedOutOf(folder, error) is not { } served)
        {
            return ExitCode.EngineError;
        }

        return AskIt(folder, served, asked.Method, output, error);
    }

    private static int ListTheMethods(bool asJson, TextWriter output)
    {
        if (asJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(MethodListing.OfAServedWorld(), EconJsonContext.Default.MethodListing));
            return ExitCode.Ok;
        }

        foreach (var method in ServedMethods.All)
        {
            output.WriteLine($"{method.Name,-18} takes {method.Takes ?? "nothing"}");
            output.WriteLine($"  {method.Means}");
        }

        return ExitCode.Ok;
    }

    private static int AskIt(
        string folder,
        ConnectionFile served,
        string method,
        TextWriter output,
        TextWriter error)
    {
        string response;
        try
        {
            using var client = ControlClient.ConnectTo(served.Endpoint, served.Token);
            response = client.Call(method);
        }
        catch (IOException cannotBeReached)
        {
            error.WriteLine($"Cannot call the world served out of '{folder}': {cannotBeReached.Message}");
            return ExitCode.EngineError;
        }

        JsonAnswer.Write(output, response);
        return TheAnswersCode(response, error);
    }

    // A response carrying an error is an answer, not a failure of the call: the shell is told what went
    // wrong as well, because what a verb prints to its output is the JSON a tool reads.
    private static int TheAnswersCode(string response, TextWriter error)
    {
        using var answer = JsonDocument.Parse(response);
        if (!answer.RootElement.TryGetProperty("error", out var refused))
        {
            return ExitCode.Ok;
        }

        var code = refused.GetProperty("code").GetInt32();
        var said = refused.GetProperty("message").GetString();
        error.WriteLine(FormattableString.Invariant($"The world refused the request ({code}): {said}"));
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
