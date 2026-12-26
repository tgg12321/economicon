// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ new-game &lt;folder&gt; [--json]</c>: writes a new game on this engine into a folder of
/// its own and says what it wrote. The game it writes reaches the engine the way <c>../tradegame-game</c>
/// does - its own build props walk up for the engine checkout beside it (questions.md, A1) - so the folder
/// has to be beside such a checkout and never inside one.
/// </summary>
internal static class NewGameCommand
{
    internal static int Run(string[] options, TextWriter output, TextWriter error)
    {
        if (options is not [var named, .. var rest] || named.StartsWith('-') || !TheRestIsJsonOrNothing(rest, out var asJson))
        {
            error.WriteLine($"Usage: {Verbs.NewGame.Usage}. Got: econ new-game {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        // A path is an input whose forms cannot be listed, so it gets a boundary: whatever the operating
        // system will not make a path of is answered as the usage error it is, and not as a crash.
        string folder;
        try
        {
            folder = Path.GetFullPath(named);
        }
        catch (Exception problem) when (problem is ArgumentException or PathTooLongException or NotSupportedException)
        {
            error.WriteLine($"'{named}' is no folder this system can make: {problem.Message}");
            return ExitCode.UsageError;
        }

        if (Refusal(folder) is { } refusal)
        {
            error.WriteLine(refusal);
            return ExitCode.UsageError;
        }

        ImmutableArray<string> files;
        try
        {
            files = GameStarter.WriteInto(folder);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Could not write a game into {folder}: {problem.Message}");
            return ExitCode.EngineError;
        }

        if (asJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(new GameWritten(folder, files), EconJsonContext.Default.GameWritten));
            return ExitCode.Ok;
        }

        SayItPlainly(output, folder, files);
        return ExitCode.Ok;
    }

    private static bool TheRestIsJsonOrNothing(string[] rest, out bool asJson)
    {
        asJson = rest is ["--json"];
        return asJson || rest.Length == 0;
    }

    // Why a folder cannot have a game written into it, or null where it can. Both answers are a usage error:
    // the folder the command line named is the thing that is wrong, and nothing is written either way.
    private static string? Refusal(string folder)
    {
        if (GameStarter.TheEngineCheckoutAround(folder) is { } checkout)
        {
            return $"Cannot write a game into {folder}: {Path.Combine(checkout, GameStarter.TheEnginesSolution)} "
                + "makes that folder part of the engine's own checkout. A game sits beside the engine "
                + "checkout, not inside it.";
        }

        if (File.Exists(folder))
        {
            return $"Cannot write a game into {folder}: that is a file, not a folder.";
        }

        return Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any()
            ? $"Cannot write a game into {folder}: it already holds files. Name a folder that is empty or "
                + "not there yet."
            : null;
    }

    private static void SayItPlainly(TextWriter output, string folder, ImmutableArray<string> files)
    {
        output.WriteLine($"Wrote a new game into {folder}:");
        foreach (var file in files)
        {
            output.WriteLine($"  {file}");
        }

        output.WriteLine(
            $"Read {Path.Combine(folder, "README.md")} next: it says where the engine has to be and how to "
            + "build and run the game.");
    }
}
