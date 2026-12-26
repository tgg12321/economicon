// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// The names <c>econ call</c> does not know itself: a console command a module of the served world registered.
/// Its declaration is asked of the world (<see cref="ServedMethods.Console"/>), and from there it is called
/// exactly as a method of the control API is, with the same reading of its arguments.
/// </summary>
internal static partial class CallCommand
{
    private static int AskAModulesCommand(CallOptions asked, TextWriter output, TextWriter error)
    {
        // With no world to ask, a name that is no method of the control API is a mistake in the command line.
        if (asked.Run is null && ConnectionFile.NewestServedIn(asked.RunsFolder) is null)
        {
            error.WriteLine(NothingAnswers(asked.Method));
            return ExitCode.UsageError;
        }

        if (NamesARunFolderThatIsNotThere(asked, error))
        {
            return ExitCode.UsageError;
        }

        if (TheRunFolder(asked, error) is not { } folder
            || TheWorldServedOutOf(folder, error) is not { } served)
        {
            return ExitCode.EngineError;
        }

        ConsoleEntry? command;
        string registered;
        try
        {
            command = TheCommandTheWorldDeclares(asked.Method, served, out registered);
        }
        catch (IOException cannotBeReached)
        {
            error.WriteLine($"Cannot call the world served out of '{folder}': {cannotBeReached.Message}");
            return ExitCode.EngineError;
        }

        if (command is null)
        {
            error.WriteLine($"{NothingAnswers(asked.Method)} The modules of the world served out of '{folder}' "
                + $"registered {registered}.");
            return ExitCode.EngineError;
        }

        return TheRequestsArguments(command, asked.Arguments, error, out var arguments)
            ? AskIt(folder, served, command.Name, arguments, output, error)
            : ExitCode.UsageError;
    }

    private static string NothingAnswers(string name) =>
        $"No served world answers '{name}'. The methods are: {string.Join(", ", ServedMethods.Names)}.";

    // Reads the world's listing page by page until it holds the name. registered says what the world has
    // instead, as the first page of it and how many there are, for the refusal of a name it does not hold. A
    // host that answers no such listing serves no module's command either.
    private static ConsoleEntry? TheCommandTheWorldDeclares(
        string name, ConnectionFile served, out string registered)
    {
        using var client = ControlClient.ConnectTo(served.Endpoint, served.Token);
        var firstPage = new List<string>();
        var total = 0;
        long? from = 0;
        while (from is { } start)
        {
            using var answer = JsonDocument.Parse(client.Call(
                ServedMethods.Console.Name,
                arguments: string.Create(
                    CultureInfo.InvariantCulture,
                    $$"""{"{{ServedArguments.CommandToStartAt.Name}}":{{start}}}""")));
            if (!answer.RootElement.TryGetProperty("result", out var page))
            {
                break;
            }

            foreach (var listed in page.GetProperty("commands").EnumerateArray())
            {
                var command = listed.Deserialize(EconJsonContext.Default.ConsoleEntry)!;
                if (string.Equals(command.Name, name, StringComparison.Ordinal))
                {
                    registered = command.Name;
                    return command;
                }

                if (start == 0)
                {
                    firstPage.Add(command.Name);
                }
            }

            total = page.GetProperty("total").GetInt32();
            var next = page.GetProperty("next");
            from = next.ValueKind == JsonValueKind.Null ? null : next.GetInt64();
        }

        registered = TheNames(firstPage, total);
        return null;
    }

    private static string TheNames(List<string> firstPage, int total)
    {
        if (total == 0)
        {
            return "no console command";
        }

        var named = string.Join(", ", firstPage);
        return firstPage.Count == total
            ? named
            : FormattableString.Invariant($"{named} and {total - firstPage.Count} more of {total}");
    }
}
