// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;

namespace IdleGame.Run;

/// <summary>
/// What a command line asks a run of the idle game for. Every run draws into a window that is hidden and
/// takes the keyboard from nothing, so starting the game on a machine somebody is using disturbs nothing;
/// how much of the game it plays before it stops is the line's to name.
/// </summary>
/// <param name="Ticks">How many ticks of the game the run plays before it asks itself to stop.</param>
/// <param name="Seed">The world seed, so two runs of the same line play the same game.</param>
/// <param name="Width">How wide the window is, in pixels, or null for the size the player's settings hold.</param>
/// <param name="Height">How tall the window is, in pixels, or null for the same.</param>
/// <param name="Report">The file the report is written to as well as to standard output, or null for none.</param>
/// <param name="Saves">The folder the save slots live in, or null for where this system keeps a game's data.</param>
/// <param name="AutosaveSeconds">How often the game saves itself, or zero to leave its own timer off.</param>
/// <param name="SaveSlot">The slot the run saves to once it has played, or null to save none by hand.</param>
/// <param name="LoadSlot">The slot the run carries a saved game on from, or null to start a new game.</param>
/// <param name="AwayCapSeconds">The longest absence the game carries on for, or zero to carry none on.</param>
/// <param name="Screen">The <c>pack:name</c> of the screen the run shows, as the base pack's layout names it.</param>
/// <param name="Control">
/// The folder a control client finds this run through, or null for no control at all: nothing is listened
/// for, no token is made and no connection file is written. A run serving control plays on until a client
/// stops it, whatever <paramref name="Ticks"/> says, because what it plays is the client's to drive.
/// </param>
/// <param name="Mods">
/// The folders of the packs loaded over the game's own, in the order they load, or none for the game alone.
/// Nothing here is a mod's name: a run is handed folders and loads them as packs like any other, so a mod a
/// player wrote reaches the game by the same line as the ones shipped beside it.
/// </param>
/// <param name="PlayerFolder">
/// The folder the player's own settings live in, or null for the place this system keeps them. A run handed
/// one never reaches the real folder, which is what every test and a portable install want
/// (<see cref="Economicon.Platform.PlayerFolder"/>).
/// </param>
/// <param name="Window">
/// Whether the window is shown and can be typed into, which is how a person sits down and plays. A run that
/// asks for one plays until the window is closed, whatever <paramref name="Ticks"/> says, and a run that
/// does not stays hidden and takes the keyboard from nothing. A served run has a window either way, so this
/// asks only whether it is seen.
/// </param>
internal sealed record IdleGameArguments(
    long Ticks,
    int Seed,
    int? Width = null,
    int? Height = null,
    string? Report = null,
    string? Saves = null,
    int AutosaveSeconds = IdleGameArguments.DefaultAutosaveSeconds,
    int? SaveSlot = null,
    int? LoadSlot = null,
    int AwayCapSeconds = TimeAway.DefaultCapSeconds,
    string Screen = IdleGameArguments.DefaultScreen,
    string? Control = null,
    string? PlayerFolder = null,
    ImmutableArray<string> Mods = default,
    bool Window = false)
{
    /// <summary>
    /// The pack folders loaded over the game's own, in load order, empty for the game alone. Held as a
    /// property of its own so a line that named none reads as no mods rather than as an array nothing made.
    /// </summary>
    public ImmutableArray<string> Mods { get; init; } = Mods.IsDefault ? [] : Mods;

    /// <summary>How the program is called, printed with every refusal.</summary>
    public const string Usage =
        "Usage: IdleGame.Run [--window] [--ticks <whole number>] [--seed <whole number>]"
        + " [--size <width>x<height>] [--report <file.json>] [--saves <folder>]"
        + " [--autosave-seconds <whole number, 0 for none>] [--save-slot <slot>] [--load <slot>]"
        + " [--away-cap-seconds <whole number, 0 for none>] [--screen <pack:name>]"
        + " [--control <run folder>] [--player-folder <folder>] [--mod <pack folder>]...";

    /// <summary>
    /// The screen a run shows when the line names none: the workshops, which is what a new game opens on.
    /// The ID is the base pack's own, so a pack that renames the screen renames what a line asks for.
    /// </summary>
    public const string DefaultScreen = "idle.screens:workshops";

    /// <summary>
    /// How many ticks of the game a run plays when the line does not name a number: one, which is what shows
    /// the world really runs while the frames are drawn, and the shortest run an agent can ask for.
    /// </summary>
    public const long DefaultTicks = 1;

    /// <summary>The fewest ticks a run plays: a run whose world never ticked never played the game.</summary>
    public const long FewestTicks = 1;

    /// <summary>
    /// How often the game saves itself when the line names no interval: every minute, which is short enough
    /// that a crash costs a player little of an idle game's slow progress and long enough that the writing
    /// thread is idle almost always (work/m7-idle-game/progress.md, T4). A seconds count and not a TimeSpan,
    /// because a program that draws holds no static field of its own.
    /// </summary>
    public const int DefaultAutosaveSeconds = 60;

    /// <summary>
    /// The longest interval a line may ask the game to save itself at: a day, past which an interval is
    /// almost certainly a mistyped number rather than a game meant to save once.
    /// </summary>
    public const int LongestAutosaveSeconds = 24 * 60 * 60;

    /// <summary>
    /// What a line names to be given a window it can see, click and type into. The one option a run takes
    /// with no value of its own.
    /// </summary>
    public const string WindowOption = "--window";

    /// <summary>The seed a run takes when the line does not name one.</summary>
    public const int DefaultSeed = 1;

    /// <summary>The smallest seed a run takes: a seed is a whole number and zero is one of them.</summary>
    public const int SmallestSeed = 0;

    /// <summary>The smallest window a run draws into: a test target may be tiny, but not empty.</summary>
    public const int SmallestSide = 1;

    /// <summary>
    /// The largest window a run draws into, in pixels on a side. Past the 2560x1440 the engine's frame budget
    /// is stated at, with room for a larger screen, and inside what every supported GPU takes as a texture.
    /// </summary>
    public const int LargestSide = 4096;

    /// <summary>
    /// Reads one command line, or gives null and sets <paramref name="error"/> to a message naming the part
    /// that was wrong. <paramref name="error"/> is empty when a line was read.
    /// </summary>
    public static IdleGameArguments? Parse(ReadOnlySpan<string> args, out string error)
    {
        var arguments = new IdleGameArguments(DefaultTicks, DefaultSeed);
        while (args.Length > 0)
        {
            // Before the value check: the window is asked for by naming it and nothing else, so whatever
            // follows it on the line is the next option and not its value.
            if (string.Equals(args[0], WindowOption, StringComparison.Ordinal))
            {
                arguments = arguments with { Window = true };
                args = args[1..];
                continue;
            }

            if (args.Length < 2 || !IsAValue(args[1]))
            {
                error = $"'{args[0]}' needs a value. {Usage}";
                return null;
            }

            if (Read(args[0], args[1], ref arguments) is { } refusal)
            {
                error = $"{refusal} {Usage}";
                return null;
            }

            args = args[2..];
        }

        error = string.Empty;
        return arguments;
    }

    // What was wrong with one option and its value, or null when it was read into arguments.
    private static string? Read(string option, string value, ref IdleGameArguments arguments) => option switch
    {
        "--ticks" or "--seed" or "--size" => ReadWhatIsPlayed(option, value, ref arguments),
        "--report" or "--saves" or "--autosave-seconds" or "--save-slot" or "--player-folder" =>
            ReadWhereItsFilesGo(option, value, ref arguments),
        "--load" or "--away-cap-seconds" => ReadWhatIsCarriedOn(option, value, ref arguments),
        "--screen" => ReadTheScreen(value, ref arguments),
        "--mod" => ReadAMod(value, ref arguments),
        "--control" => ReadTheControlFolder(value, ref arguments),
        _ => $"The option '{option}' is not one a run takes.",
    };

    // The options that say what game is played and how big a window it is drawn into.
    private static string? ReadWhatIsPlayed(string option, string value, ref IdleGameArguments arguments)
    {
        switch (option)
        {
            case "--ticks" when TryReadTicks(value, out var ticks):
                arguments = arguments with { Ticks = ticks };
                return null;
            case "--ticks":
                return $"--ticks needs a whole number of {FewestTicks} or more. Got: '{value}'.";
            case "--seed" when TryReadWholeNumber(value, out var seed, SmallestSeed):
                arguments = arguments with { Seed = seed };
                return null;
            case "--seed":
                return $"--seed needs a whole number of {SmallestSeed} or more. Got: '{value}'.";
            case "--size" when TryReadSize(value, out var width, out var height):
                arguments = arguments with { Width = width, Height = height };
                return null;
            default:
                return $"--size needs <width>x<height>, each from {SmallestSide} to {LargestSide} pixels. Got: '{value}'.";
        }
    }

    // The options that say where the run's own files go and how often it saves itself.
    private static string? ReadWhereItsFilesGo(string option, string value, ref IdleGameArguments arguments)
    {
        switch (option)
        {
            case "--report":
                arguments = arguments with { Report = value };
                return null;
            case "--saves":
                arguments = arguments with { Saves = value };
                return null;
            case "--player-folder":
                arguments = arguments with { PlayerFolder = value };
                return null;
            case "--autosave-seconds" when TryReadWholeNumber(value, out var seconds, 0)
                && seconds <= LongestAutosaveSeconds:
                arguments = arguments with { AutosaveSeconds = seconds };
                return null;
            case "--autosave-seconds":
                return $"--autosave-seconds needs a whole number from 0 to {LongestAutosaveSeconds}. Got: '{value}'.";
            case "--save-slot" when TryReadWholeNumber(value, out var slot, 0) && slot < SaveSlots.SlotCount:
                arguments = arguments with { SaveSlot = slot };
                return null;
            default:
                return $"--save-slot needs a whole number from 0 to {SaveSlots.SlotCount - 1}. Got: '{value}'.";
        }
    }

    // The options that say what saved game the run carries on and how much of the time away it carries on for.
    private static string? ReadWhatIsCarriedOn(string option, string value, ref IdleGameArguments arguments)
    {
        switch (option)
        {
            case "--load" when TryReadWholeNumber(value, out var slot, 0) && slot < SaveSlots.SlotCount:
                arguments = arguments with { LoadSlot = slot };
                return null;
            case "--load":
                return $"--load needs a whole number from 0 to {SaveSlots.SlotCount - 1}. Got: '{value}'.";
            case "--away-cap-seconds" when TryReadWholeNumber(value, out var seconds, 0)
                && seconds <= TimeAway.LongestCapSeconds:
                arguments = arguments with { AwayCapSeconds = seconds };
                return null;
            default:
                return $"--away-cap-seconds needs a whole number from 0 to {TimeAway.LongestCapSeconds}. Got: '{value}'.";
        }
    }

    // The screen the run shows. Which screens there are is the pack's to say and not this program's, so the
    // value is read for the shape of an ID here and checked against the screens the load published in the
    // run itself, which is where the list of them is.
    private static string? ReadTheScreen(string value, ref IdleGameArguments arguments)
    {
        if (value.Split(':') is not [{ Length: > 0 }, { Length: > 0 }])
        {
            return $"--screen needs a screen's ID written as <pack>:<name>. Got: '{value}'.";
        }

        arguments = arguments with { Screen = value };
        return null;
    }

    // One more pack folder loaded over the game's own. The option repeats, and the order the line gives is
    // the order they load in, because a pack that patches another has to load after it.
    private static string? ReadAMod(string value, ref IdleGameArguments arguments)
    {
        arguments = arguments with { Mods = arguments.Mods.Add(value) };
        return null;
    }

    // The folder a client finds this run through. Its name is the run ID, so whether it exists and what it
    // may be written to is the serve's own to say, which is where a refusal names the folder itself.
    private static string? ReadTheControlFolder(string value, ref IdleGameArguments arguments)
    {
        arguments = arguments with { Control = value };
        return null;
    }

    // An option's value and not the next option: a missing value would otherwise be read as one. A negative
    // number is a value, so that a run that asked for one is told the number is wrong, not that it gave none.
    private static bool IsAValue(string text) =>
        text.Length > 0 && (text[0] != '-' || (text.Length > 1 && char.IsAsciiDigit(text[1])));

    // Digits only: no sign, no spaces, no separators, so a negative or fractional number is refused here.
    private static bool TryReadWholeNumber(string text, out int number, int smallest) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= smallest;

    // The same for the ticks a run plays, which a game counts in a whole number no screen's size bounds.
    private static bool TryReadTicks(string text, out long ticks) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ticks) && ticks >= FewestTicks;

    private static bool TryReadSize(string size, out int width, out int height)
    {
        (width, height) = (0, 0);
        return size.Split('x') is [var first, var second]
            && TryReadWholeNumber(first, out width, SmallestSide)
            && TryReadWholeNumber(second, out height, SmallestSide)
            && width <= LargestSide
            && height <= LargestSide;
    }
}
