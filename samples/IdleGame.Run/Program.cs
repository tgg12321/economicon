// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Content;
using Economicon.Platform;
using IdleGame.Presentation;

namespace IdleGame.Run;

/// <summary>
/// Runs the idle game and writes one line of JSON saying what it played. It owns its main thread, which a
/// test does not (macOS creates a GPU device only there), so this is what shows the game really runs.
/// <c>dotnet run -c Release --project samples/IdleGame.Run</c> plays it in a hidden window and stops.
/// </summary>
internal static class Program
{
    /// <summary>
    /// How long a run waits for the game's world to reach the tick it was asked for before it gives up. The
    /// world runs at its own rate beside the frames, so this is the simulation's own time and not drawing's.
    /// </summary>
    public static TimeSpan LongestPlay => TimeSpan.FromSeconds(30);

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>
    /// Runs one command line, writing to the given streams, and returns the code it exits with. The pack is
    /// the one beside the program unless <paramref name="content"/> names another folder, and a run gives up
    /// on its world after <paramref name="longestPlay"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, string? content = null, TimeSpan? longestPlay = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (IdleGameArguments.Parse(args, out var refusal) is not { } arguments)
        {
            error.WriteLine(refusal);
            return ExitCode.UsageError;
        }

        // The top of the program, where a failure becomes a message and a code instead of a stack trace.
        try
        {
            var played = Play(
                arguments, content ?? IdleGameRun.BesideTheProgram, longestPlay ?? LongestPlay, error);
            return Written(played, arguments, output, error);
        }
        catch (DllNotFoundException unavailable)
        {
            error.WriteLine($"The game cannot render on this machine: {unavailable.Message}");
            return ExitCode.SdlFailed;
        }
        catch (PlatformException unavailable)
        {
            error.WriteLine($"The game cannot render on this machine: {unavailable.Message}");
            return ExitCode.SdlFailed;
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.CheckFailed;
        }
        catch (IOException destination)
        {
            error.WriteLine(CouldNotWrite(arguments, destination));
            return ExitCode.CheckFailed;
        }
        catch (UnauthorizedAccessException destination)
        {
            error.WriteLine(CouldNotWrite(arguments, destination));
            return ExitCode.CheckFailed;
        }
    }

    // The report, written where it was asked for as well as to the program's own output, and the code the
    // run exits with. A run that drew no frame or ticked no world exits nonzero, so a game that never
    // started cannot be read as one that happened to do nothing. Internal, not private, because what a
    // player is told about a mod the game left out is tested here without a GPU device
    // (work/m7-release-build/progress.md, T13).
    internal static int Written(
        IdleGameReport report, IdleGameArguments arguments, TextWriter output, TextWriter error)
    {
        // Before the report, so a player watching a console sees what the game would not load before the
        // wall of JSON: a mod left out is never passed over in silence (.claude/rules/moddability.md).
        foreach (var refused in report.RefusedMods)
        {
            error.WriteLine($"This mod in the {InstalledMods.FolderName} folder was not loaded: {refused}");
        }

        output.WriteLine(report.ToJson());
        if (arguments.Report is { } file)
        {
            File.WriteAllText(file, report.ToJson());
        }

        if (report.Played)
        {
            return ExitCode.Ok;
        }

        error.WriteLine(WhatItPlayedInstead(report));
        return ExitCode.CheckFailed;
    }

    // The game one command line plays: a run a client drives, or a run that plays what the line named and
    // stops on its own.
    private static IdleGameReport Play(
        IdleGameArguments arguments, string content, TimeSpan longestPlay, TextWriter error)
    {
        using var game = IdleGameRun.Open(arguments, content);

        // A run a client drives plays what the client asks for and stops when it says so, and a run at a
        // window plays until the player closes it, so none of the waiting below is either one's: the ticks,
        // the save and the longest play are the line's way of saying what an unattended run does.
        return arguments.Control is { } runFolder
            ? ControlledPlay.Serve(game, runFolder, error)
            : arguments.Window
                ? PlayedAtTheWindow(game)
                : PlayedUnattended(game, arguments, longestPlay);
    }

    // The game a person plays: frame after frame until the window is closed or the game asks itself to stop,
    // with nothing of the line's tick count or the longest play bounding it. NextFrame pumps the window's own
    // events, so closing and resizing are the host's lifetime handling and nothing this program repeats.
    private static IdleGameReport PlayedAtTheWindow(IdleGameRun game)
    {
        while (!game.StopRequested)
        {
            game.Frame();
        }

        // Before the report, so a run closed while its own timer had a save in flight does not report fewer
        // saves than it wrote. Nothing is asked for after this.
        game.WaitForTheSavesAskedFor();
        return game.Report();
    }

    // Draws frame after frame until the run is asked to stop, which this loop asks for itself once the world
    // has reached the tick the line named and a frame has drawn the game it reached. The world runs at its
    // own rate on its own thread, so the frames here are what a player would see while it does; a window
    // closed from outside asks for the stop first, and the loop leaves on that frame. The wait bounds a world
    // that cannot tick at all, and a picture whose resources never arrive, either of which would otherwise
    // leave a run of a script or a gate hanging for ever.
    private static IdleGameReport PlayedUnattended(
        IdleGameRun game, IdleGameArguments arguments, TimeSpan longestPlay)
    {
        var waited = Stopwatch.StartNew();
        var savesWanted = arguments.SaveSlot is null ? 0 : 1;
        var askedForTheSave = false;
        var caughtUp = 0L;
        while (!game.StopRequested)
        {
            game.Frame();

            // A catch-up of the whole cap is tens of thousands of ticks and takes seconds of real time, so
            // the wait below starts again at every tick it runs: what it bounds is a world that cannot tick
            // at all, and a catch-up that is getting on with it is not that.
            if (game.TicksCaughtUp != caughtUp)
            {
                caughtUp = game.TicksCaughtUp;
                waited.Restart();
            }

            // The catch-up as well as the ticks the line asked for: a run that carried a saved game on has
            // not played the game it was asked for until the time it was away has been run.
            var played = game.HasPlayed(arguments.Ticks) && !game.CatchingUpStill;
            if (played && !askedForTheSave && savesWanted > 0)
            {
                // Once, and only once the game has played what it was asked for, so the save holds a game
                // that was really played rather than a world that had not started.
                game.AskForASave(arguments.SaveSlot!.Value);
                askedForTheSave = true;
            }

            // The save as well as the ticks: it is taken at a tick boundary and written on a thread of its
            // own, so a run that stopped the moment it asked for one would stop before the world's thread
            // had taken it. The wait below bounds a game whose save never arrives.
            if ((played && game.SavesWritten >= savesWanted) || waited.Elapsed >= longestPlay)
            {
                game.RequestStop();
            }
        }

        // Before the report, so a run that stopped while a save was in flight does not report fewer saves
        // than it wrote. Nothing is asked for after this.
        game.WaitForTheSavesAskedFor();
        return game.Report();
    }

    // What an incomplete run got as far as doing, so a run whose world fell short of the ticks it was asked
    // for can be told from one that never drew a frame.
    private static string WhatItPlayedInstead(IdleGameReport report) =>
        $"The game drew {report.Frames} frames and its world reached tick {report.Tick} of the "
        + $"{report.RequestedTicks} it was asked to play.";

    // Writing the report is the last thing a run does, so a destination the file system refuses only once it
    // is opened (a file another program holds, a folder that denies the write) costs a played game.
    private static string CouldNotWrite(IdleGameArguments arguments, Exception destination) =>
        $"The game played but could not write its report to '{arguments.Report}': {destination.Message}";
}
