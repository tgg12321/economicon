// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// Every method the control API has: those a world under <c>econ serve</c> answers and those only a game host
/// holding a run that is going on answers. This is the list <c>econ call</c> prints when no method is named
/// and the one it checks a named method against, and <see cref="ServedWorld"/> names its methods out of it
/// (.claude/rules/visibility.md: an agent learns what it can ask without reading code).
/// </summary>
internal static class ServedMethods
{
    /// <summary>The tick <c>world:run-to</c> runs the world on to.</summary>
    public static readonly ConsoleArgument TickToRunTo = new(
        "tick",
        ConsoleArgumentKind.WholeNumber,
        "The tick to run the world on to, which cannot be one it has already gone by.");

    /// <summary>The grid store <c>world:field-image</c> draws a column of.</summary>
    public static readonly ConsoleArgument StoreToDraw = new(
        "store",
        ConsoleArgumentKind.Text,
        "The pack:name of the store to draw, which is a table store registered with a width and a height.");

    /// <summary>Which column of that store <c>world:field-image</c> draws.</summary>
    public static readonly ConsoleArgument ColumnToDraw = new(
        "column",
        ConsoleArgumentKind.WholeNumber,
        "Which of the store's columns to draw, numbered from 0 in the order its module registered them.");

    /// <summary>The tunable <c>world:set-tunable</c> sets.</summary>
    public static readonly ConsoleArgument TunableToSet = new(
        "tunable",
        ConsoleArgumentKind.Text,
        "The pack:name of the tunable to set, as the module that registered it named it.");

    /// <summary>Which kind of number that value is, as the engine reads a set of a tunable.</summary>
    public static readonly ConsoleArgument ValueTypeToSet = new(
        "type",
        ConsoleArgumentKind.Text,
        "What kind of number the tunable holds: 'whole' for a whole number or 'rate' for a rate.");

    /// <summary>The value <c>world:set-tunable</c> sets that tunable to.</summary>
    public static readonly ConsoleArgument ValueToSet = new(
        "value",
        ConsoleArgumentKind.WholeNumber,
        "The value to set, in the tunable's own units: a rate is given as the whole number it is stored as.");

    /// <summary>The command type <c>world:submit-command</c> submits.</summary>
    public static readonly ConsoleArgument CommandToSubmit = new(
        "command",
        ConsoleArgumentKind.Text,
        "The pack:name of the command type to submit, which a module of this world must have registered.");

    /// <summary>The bytes that command carries.</summary>
    public static readonly ConsoleArgument PayloadToSubmit = new(
        "payload",
        ConsoleArgumentKind.Text,
        "The command's input as hexadecimal, two digits a byte, as a scenario file writes a payload.");

    /// <summary>The state <c>world:query</c> reads.</summary>
    public static readonly ConsoleArgument StateToQuery = new(
        "query",
        ConsoleArgumentKind.Text,
        $"What to read, as '{StateQuery.Form}', '{StateQuery.EntityForm}', '{StateQuery.SeriesForm}', "
            + $"'{StateQuery.DefForm}' for a def of the content the world is running on, "
            + $"'{StateQuery.IdsForm}' for the table mapping its numbers back to IDs, "
            + $"'{StateQuery.MetricsForm}' for the metric series it holds, "
            + $"'{StateQuery.ViewsForm}' for the inspector views its modules registered, or "
            + $"'{StateQuery.ViewForm}' for the rows of one.");

    /// <summary>Which row of that state <c>world:query</c> answers from.</summary>
    public static readonly ConsoleArgument RowToStartAt = new(
        "from",
        ConsoleArgumentKind.WholeNumber,
        "Which row, component or sample to answer from, numbered from 0; left out, the answer starts at 0.",
        Optional: true);

    /// <summary>How many of them <c>world:query</c> answers at once.</summary>
    public static readonly ConsoleArgument RowsInThePage = new(
        "limit",
        ConsoleArgumentKind.WholeNumber,
        "How many to answer at once; left out, the scenario's own page size, and never more than this host "
            + "reads at once.",
        Optional: true);

    /// <summary>The state <c>world:watch</c> watches.</summary>
    public static readonly ConsoleArgument StateToWatch = new(
        "query",
        ConsoleArgumentKind.Text,
        $"The one value to watch, as '{StateQuery.Form}' or '{StateQuery.EntityForm}/field': a whole store or "
            + "a value the world does not hold cannot be watched.");

    /// <summary>Which change <c>world:watched</c> answers from.</summary>
    public static readonly ConsoleArgument ChangeToStartAt = new(
        "from",
        ConsoleArgumentKind.WholeNumber,
        "Which change to answer from, counted from the first this world ever saw, as the call that set the "
            + "watch answered; left out, the oldest the world still holds.",
        Optional: true);

    /// <summary>How many changes <c>world:watched</c> answers at once.</summary>
    public static readonly ConsoleArgument ChangesInThePage = new(
        "limit",
        ConsoleArgumentKind.WholeNumber,
        "How many changes to answer at once; left out, the scenario's own page size, and never more than this "
            + "host reads at once.",
        Optional: true);

    /// <summary>Which tunable <c>world:tunables</c> answers from.</summary>
    public static readonly ConsoleArgument TunableToStartAt = new(
        "from",
        ConsoleArgumentKind.WholeNumber,
        "Which tunable to answer from, numbered from 0 in the order their IDs sort in; left out, the first.",
        Optional: true);

    /// <summary>How many tunables <c>world:tunables</c> answers at once.</summary>
    public static readonly ConsoleArgument TunablesInThePage = new(
        "limit",
        ConsoleArgumentKind.WholeNumber,
        "How many tunables to answer at once; left out, the scenario's own page size, and never more than "
            + "this host reads at once.",
        Optional: true);

    /// <summary>Which console command <c>world:console</c> answers from.</summary>
    public static readonly ConsoleArgument CommandToStartAt = new(
        "from",
        ConsoleArgumentKind.WholeNumber,
        "Which command to answer from, numbered from 0 in the order their names sort in; left out, the first.",
        Optional: true);

    /// <summary>How many console commands <c>world:console</c> answers at once.</summary>
    public static readonly ConsoleArgument CommandsInThePage = new(
        "limit",
        ConsoleArgumentKind.WholeNumber,
        "How many commands to answer at once; left out, the scenario's own page size, and never more than "
            + "this host reads at once.",
        Optional: true);

    /// <summary>Which reload <c>world:reloads</c> answers from.</summary>
    public static readonly ConsoleArgument ReloadToStartAt = new(
        "from",
        ConsoleArgumentKind.WholeNumber,
        "Which reload to answer from, counted from the first this run had; left out, the oldest it still holds.",
        Optional: true);

    /// <summary>How many reloads <c>world:reloads</c> answers at once.</summary>
    public static readonly ConsoleArgument ReloadsInThePage = new(
        "limit",
        ConsoleArgumentKind.WholeNumber,
        "How many reloads to answer at once; left out, the scenario's own page size, and never more than this "
            + "host reads at once.",
        Optional: true);

    /// <summary>The setting <c>host:read-setting</c>, <c>host:set-setting</c> and <c>host:reset-setting</c> work on.</summary>
    public static readonly ConsoleArgument SettingToWorkOn = new(
        "setting",
        ConsoleArgumentKind.Text,
        "The pack:name of the player setting, as host:settings lists it.");

    /// <summary>What <c>host:set-setting</c> sets that setting to.</summary>
    public static readonly ConsoleArgument SettingValueToSet = new(
        "value",
        ConsoleArgumentKind.Text,
        "What to set it to: a whole setting's number, or a choice's option as host:settings names it.");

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
        [CommandToStartAt, CommandsInThePage],
        "Answers a page of the console commands this world's modules registered, each with the name it is "
            + "called by, what it does and what it takes.");

    public static readonly ConsoleEntry FieldImage = new(
        "world:field-image",
        [StoreToDraw, ColumnToDraw],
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
        [StateToQuery, RowToStartAt, RowsInThePage],
        "Answers a page of the world's state as it stands: what was asked for, its shape, how much of it there "
            + "is in all and which row the next page starts at. State the world does not hold is refused.");

    public static readonly ConsoleEntry Reloads = new(
        "world:reloads",
        [ReloadToStartAt, ReloadsInThePage],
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
        [TickToRunTo],
        "Runs the world on until it is at the tick asked for and answers that tick; a tick it is already past "
            + "is refused and nothing runs.");

    /// <summary>Which view <c>world:screenshot</c> pictures on its own.</summary>
    public static readonly ConsoleArgument ViewToPicture = new(
        "view",
        ConsoleArgumentKind.Text,
        "Which open view to draw on its own, as 'pack:name'; left out, the picture is of the window as it "
            + "stands and no frame is drawn for it.",
        Optional: true);

    /// <summary>How wide that view's picture is.</summary>
    public static readonly ConsoleArgument PictureWidth = new(
        "width",
        ConsoleArgumentKind.WholeNumber,
        "How wide the view's picture is in pixels, up to the renderer's limit on a side; needed with 'view' "
            + "and refused without it.",
        Optional: true);

    /// <summary>How tall that view's picture is.</summary>
    public static readonly ConsoleArgument PictureHeight = new(
        "height",
        ConsoleArgumentKind.WholeNumber,
        "How tall the view's picture is in pixels, up to the renderer's limit on a side; needed with 'view' "
            + "and refused without it.",
        Optional: true);

    /// <summary>Which bound action the pictured frame answers a press of.</summary>
    public static readonly ConsoleArgument ActionToPress = new(
        "press",
        ConsoleArgumentKind.Text,
        "Which bound action, as 'pack:name', to press the key of on the frame the picture is taken from, so "
            + "a picture can be of a run answering an input; left out, nothing is pressed. A game host alone "
            + "answers this: a served world has no window and no input to press.",
        Optional: true);

    public static readonly ConsoleEntry Screenshot = new(
        "world:screenshot",
        [ViewToPicture, PictureWidth, PictureHeight, ActionToPress],
        "Saves the picture a game host is showing into this run's folder, drawing no frame for it, and "
            + "answers where that picture is, how big it is, which view it is of and which frame and tick it "
            + "holds. Named a view and a size, it draws that one view alone at that size instead, leaving "
            + "the window's own views as they were. A world under 'econ serve' answers this only where "
            + "presentation views were handed in with it, and then only for a named view at a named size: a "
            + "serve has no window of its own to picture.");

    public static readonly ConsoleEntry SetTunable = new(
        "world:set-tunable",
        [TunableToSet, ValueTypeToSet, ValueToSet],
        "Sets one of the world's tunables for the next tick to run and answers where that set landed; a "
            + "tunable the world does not have, a value of the wrong kind or one outside its range is refused.");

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
        [CommandToSubmit, PayloadToSubmit],
        "Submits one command for the next tick to run and answers where it landed; a command type this world "
            + "does not register, or input that type cannot read, is refused.");

    public static readonly ConsoleEntry Tunables = new(
        "world:tunables",
        [TunableToStartAt, TunablesInThePage],
        "Answers a page of the tunables the world's modules registered, in the order their IDs sort in: each "
            + "with its pack:name, the kind of value it holds, the lowest and highest a set may give it and "
            + "what it is set to now. A rate's numbers are the whole numbers it is stored as, which is the "
            + "form 'world:set-tunable' takes one in.");

    public static readonly ConsoleEntry Watch = new(
        "world:watch",
        [StateToWatch],
        "Has the world watch one value from the next tick on, for as long as the run lasts, and answers which "
            + "change world:watched starts at to read only what this watch sees.");

    public static readonly ConsoleEntry Watched = new(
        "world:watched",
        [ChangeToStartAt, ChangesInThePage],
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
        [SettingToWorkOn],
        "Answers one player setting as it stands, changing nothing; a setting nothing declared is refused "
            + "and says what there is.");

    public static readonly ConsoleEntry SetSetting = new(
        "host:set-setting",
        [SettingToWorkOn, SettingValueToSet],
        "Changes one player setting and answers it as it now stands, with when the change reaches whoever "
            + "declared it; a setting nothing declared, or a value it cannot take, is refused and changes "
            + "nothing. The change lasts as long as the serve: a player's own file is what econ settings "
            + "reads and writes.");

    public static readonly ConsoleEntry ResetSetting = new(
        "host:reset-setting",
        [SettingToWorkOn],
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
