// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// Every method the control API has: those a world under <c>econ serve</c> answers and those only a game host
/// holding a run that is going on answers. This is the list <c>econ call</c> prints when no method is named
/// and the one it checks a named method against, and <see cref="ServedWorld"/> names its methods out of it
/// (.claude/rules/visibility.md: an agent learns what it can ask without reading code). What each method
/// takes is in <see cref="ServedArguments"/>.
/// </summary>
internal static class ServedMethods
{
    public static readonly ConsoleEntry Frame = new(
        "host:frame",
        [],
        "Answers what the frame a game host last submitted did: its own numbers, the tick every view on it "
            + "showed, and each pass of the picture with what drawing it cost. A world under 'econ serve' "
            + "has no window and submits no frame, so it does not answer this.");

    public static readonly ConsoleEntry Stop = new(
        "host:stop",
        [],
        "Ends the serve: the world answers the tick it is at, and nothing is served out of this run after that.");

    public static readonly ConsoleEntry Console = new(
        "world:console",
        [ServedArguments.CommandToStartAt, ServedArguments.CommandsInThePage],
        "Answers a page of the console commands this world's modules registered, each with the name it is "
            + "called by, what it does and what it takes.");

    public static readonly ConsoleEntry FieldImage = new(
        "world:field-image",
        [ServedArguments.StoreToDraw, ServedArguments.ColumnToDraw],
        "Draws one column of a grid store into this run's folder as a picture and answers where that picture "
            + "is and the scale its colours stand for.");

    public static readonly ConsoleEntry Pause = new(
        "world:pause",
        [],
        "Holds a run a game host is playing at the tick it has finished and answers that tick; the run keeps "
            + "drawing and answering, and only another control lets it go on. A served world runs nothing on "
            + "its own and has nothing to hold.");

    public static readonly ConsoleEntry Query = new(
        "world:query",
        [ServedArguments.StateToQuery, ServedArguments.RowToStartAt, ServedArguments.RowsInThePage],
        "Answers a page of the world's state as it stands: what was asked for, its shape, how much of it there "
            + "is in all and which row the next page starts at. State the world does not hold is refused.");

    public static readonly ConsoleEntry Reloads = new(
        "world:reloads",
        [ServedArguments.ReloadToStartAt, ServedArguments.ReloadsInThePage],
        "Answers a page of this run's content reloads, each with the tick it landed on, what became of it and "
            + "the fingerprint of the content it carried; one the world would not take says why the content "
            + "it had stays in use, with the faults the edit holds by pack, file and line.");

    public static readonly ConsoleEntry Resume = new(
        "world:resume",
        [],
        "Lets a run a game host has held go on from the tick it was held at and answers that tick. A served "
            + "world runs nothing on its own and so is never held.");

    public static readonly ConsoleEntry RunTo = new(
        "world:run-to",
        [ServedArguments.TickToRunTo],
        "Runs the world on until it is at the tick asked for and answers that tick; a tick it is already past "
            + "is refused and nothing runs.");

    public static readonly ConsoleEntry Screenshot = new(
        "world:screenshot",
        [
            ScreenshotArguments.ViewToPicture, ScreenshotArguments.PictureWidth,
            ScreenshotArguments.PictureHeight, ScreenshotArguments.ActionToPress,
        ],
        "Saves the picture a game host is showing into this run's folder, drawing no frame for it, and "
            + "answers where that picture is, how big it is, which view it is of and which frame and tick it "
            + "holds. Named a view and a size, it draws that one view alone at that size instead, leaving "
            + "the window's own views as they were. A world under 'econ serve' answers this only where "
            + "presentation views were handed in with it, and then only for a named view at a named size: a "
            + "serve has no window of its own to picture.");

    // One of the two entries that put a command into the world, which is what a console over a playback of a
    // recording refuses (ConsoleEntry.ChangesTheWorld). Running ticks is not one of them: a step or a run-to
    // over a playback plays the ticks the recording logged, which is the scrubbing itself and not a change to
    // it (work/m5-replay-scrubber/plan.json, T6).
    public static readonly ConsoleEntry SetTunable = new(
        "world:set-tunable",
        [ServedArguments.TunableToSet, ServedArguments.ValueTypeToSet, ServedArguments.ValueToSet],
        "Sets one of the world's tunables for the next tick to run and answers where that set landed; a "
            + "tunable the world does not have, a value of the wrong kind or one outside its range is refused.",
        ChangesTheWorld: true);

    public static readonly ConsoleEntry Snapshot = new(
        "world:snapshot",
        [],
        "Writes the world as it stands into this run's folder and answers where that file is and what it holds.");

    public static readonly ConsoleEntry StateHash = new(
        "world:state-hash",
        [],
        "Answers the hash of the world's state as it stands, so two runs of the same requests can be compared.");

    public static readonly ConsoleEntry Step = new(
        "world:step",
        [],
        "Runs one tick and answers the tick the world reached.");

    public static readonly ConsoleEntry SubmitCommand = new(
        "world:submit-command",
        [ServedArguments.CommandToSubmit, ServedArguments.PayloadToSubmit],
        "Submits one command for the next tick to run and answers where it landed; a command type this world "
            + "does not register, or input that type cannot read, is refused.",
        ChangesTheWorld: true);

    public static readonly ConsoleEntry Tunables = new(
        "world:tunables",
        [ServedArguments.TunableToStartAt, ServedArguments.TunablesInThePage],
        "Answers a page of the tunables the world's modules registered, in the order their IDs sort in: each "
            + "with its pack:name, the kind of value it holds, the lowest and highest a set may give it and "
            + "what it is set to now. A rate's numbers are the whole numbers it is stored as, which is the "
            + "form 'world:set-tunable' takes one in.");

    public static readonly ConsoleEntry Watch = new(
        "world:watch",
        [ServedArguments.StateToWatch],
        "Has the world watch one value from the next tick on, for as long as the run lasts, and answers which "
            + "change world:watched starts at to read only what this watch sees.");

    public static readonly ConsoleEntry Watched = new(
        "world:watched",
        [ServedArguments.ChangeToStartAt, ServedArguments.ChangesInThePage],
        "Answers a page of the changes this world's watches have seen, each with the tick and the system that "
            + "made it, what the value was and what it became.");

    public static readonly ConsoleEntry Settings = new(
        "host:settings",
        [],
        "Answers every player setting this run has declared, sorted by ID, each with what it was declared "
            + "with and what it stands at now. The settings a window is needed to offer - which screen the "
            + "game runs on - are not among them: a served run has none.");

    public static readonly ConsoleEntry ReadSetting = new(
        "host:read-setting",
        [ServedArguments.SettingToWorkOn],
        "Answers one player setting as it stands, changing nothing; a setting nothing declared is refused "
            + "and says what there is.");

    public static readonly ConsoleEntry SetSetting = new(
        "host:set-setting",
        [ServedArguments.SettingToWorkOn, ServedArguments.SettingValueToSet],
        "Changes one player setting and answers it as it now stands, with when the change reaches whoever "
            + "declared it; a setting nothing declared, or a value it cannot take, is refused and changes "
            + "nothing. The change lasts as long as the serve: a player's own file is what econ settings "
            + "reads and writes.");

    public static readonly ConsoleEntry ResetSetting = new(
        "host:reset-setting",
        [ServedArguments.SettingToWorkOn],
        "Puts one player setting back to the default it was declared with and answers it as it now stands, "
            + "with when that reaches whoever declared it.");

    public static readonly ConsoleEntry Tick = new(
        "world:tick",
        [],
        "Answers the tick the world is sitting at and, once a tick has failed, the fault, without moving it.");

    /// <summary>
    /// The methods a world under <c>econ serve</c> answers, in the order a request name sorts in, as the
    /// host's own table is ordered. <see cref="Screenshot"/> is not among them: a serve answers it only
    /// where presentation views were handed in with the world, which the <c>econ</c> binary hands none of.
    /// </summary>
    public static readonly IReadOnlyList<ConsoleEntry> OfAServedWorld =
    [
        Stop,
        Console,
        FieldImage,
        Query,
        Reloads,
        RunTo,
        SetTunable,
        Snapshot,
        StateHash,
        Step,
        SubmitCommand,
        Tick,
        Tunables,
        Watch,
        Watched,
    ];

    /// <summary>Every method a client may ask for, in that same order.</summary>
    public static readonly IReadOnlyList<ConsoleEntry> All =
    [
        Frame,
        ReadSetting,
        ResetSetting,
        SetSetting,
        Settings,
        Stop,
        .. ServedScreen.Methods,
        Console,
        FieldImage,
        Pause,
        Query,
        Reloads,
        Resume,
        RunTo,
        Screenshot,
        SetTunable,
        Snapshot,
        StateHash,
        Step,
        SubmitCommand,
        Tick,
        Tunables,
        Watch,
        Watched,
    ];

    /// <summary>Every method's name, for naming them all in one line.</summary>
    public static readonly string[] Names = [.. All.Select(method => method.Name)];

    /// <summary>The names a served world answers, for asking each of them of one.</summary>
    public static readonly string[] NamesAServedWorldAnswers =
        [.. OfAServedWorld.Select(method => method.Name)];

    /// <summary>The method of this name, or null where the control API has no such method.</summary>
    public static ConsoleEntry? Named(string name) =>
        All.FirstOrDefault(method => string.Equals(method.Name, name, StringComparison.Ordinal));
}
