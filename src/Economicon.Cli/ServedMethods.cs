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
    public static readonly ServedArgument TickToRunTo = new(
        "tick",
        ServedArgumentKind.WholeNumber,
        "The tick to run the world on to, which cannot be one it has already gone by.");

    /// <summary>The grid store <c>world:field-image</c> draws a column of.</summary>
    public static readonly ServedArgument StoreToDraw = new(
        "store",
        ServedArgumentKind.Text,
        "The pack:name of the store to draw, which is a table store registered with a width and a height.");

    /// <summary>Which column of that store <c>world:field-image</c> draws.</summary>
    public static readonly ServedArgument ColumnToDraw = new(
        "column",
        ServedArgumentKind.WholeNumber,
        "Which of the store's columns to draw, numbered from 0 in the order its module registered them.");

    /// <summary>The tunable <c>world:set-tunable</c> sets.</summary>
    public static readonly ServedArgument TunableToSet = new(
        "tunable",
        ServedArgumentKind.Text,
        "The pack:name of the tunable to set, as the module that registered it named it.");

    /// <summary>Which kind of number that value is, as the engine reads a set of a tunable.</summary>
    public static readonly ServedArgument ValueTypeToSet = new(
        "type",
        ServedArgumentKind.Text,
        "What kind of number the tunable holds: 'whole' for a whole number or 'rate' for a rate.");

    /// <summary>The value <c>world:set-tunable</c> sets that tunable to.</summary>
    public static readonly ServedArgument ValueToSet = new(
        "value",
        ServedArgumentKind.WholeNumber,
        "The value to set, in the tunable's own units: a rate is given as the whole number it is stored as.");

    /// <summary>The command type <c>world:submit-command</c> submits.</summary>
    public static readonly ServedArgument CommandToSubmit = new(
        "command",
        ServedArgumentKind.Text,
        "The pack:name of the command type to submit, which a module of this world must have registered.");

    /// <summary>The bytes that command carries.</summary>
    public static readonly ServedArgument PayloadToSubmit = new(
        "payload",
        ServedArgumentKind.Text,
        "The command's input as hexadecimal, two digits a byte, as a scenario file writes a payload.");

    /// <summary>The state <c>world:query</c> reads.</summary>
    public static readonly ServedArgument StateToQuery = new(
        "query",
        ServedArgumentKind.Text,
        $"What to read, as '{StateQuery.Form}', '{StateQuery.EntityForm}', '{StateQuery.SeriesForm}', "
            + $"'{StateQuery.DefForm}' for a def of the content the world is running on, or "
            + $"'{StateQuery.IdsForm}' for the table mapping its numbers back to IDs.");

    /// <summary>Which row of that state <c>world:query</c> answers from.</summary>
    public static readonly ServedArgument RowToStartAt = new(
        "from",
        ServedArgumentKind.WholeNumber,
        "Which row, component or sample to answer from, numbered from 0; left out, the answer starts at 0.",
        Optional: true);

    /// <summary>How many of them <c>world:query</c> answers at once.</summary>
    public static readonly ServedArgument RowsInThePage = new(
        "limit",
        ServedArgumentKind.WholeNumber,
        "How many to answer at once; left out, the scenario's own page size, and never more than this host "
            + "reads at once.",
        Optional: true);

    /// <summary>The state <c>world:watch</c> watches.</summary>
    public static readonly ServedArgument StateToWatch = new(
        "query",
        ServedArgumentKind.Text,
        $"The one value to watch, as '{StateQuery.Form}' or '{StateQuery.EntityForm}/field': a whole store or "
            + "a value the world does not hold cannot be watched.");

    /// <summary>Which change <c>world:watched</c> answers from.</summary>
    public static readonly ServedArgument ChangeToStartAt = new(
        "from",
        ServedArgumentKind.WholeNumber,
        "Which change to answer from, counted from the first this world ever saw, as the call that set the "
            + "watch answered; left out, the oldest the world still holds.",
        Optional: true);

    /// <summary>How many changes <c>world:watched</c> answers at once.</summary>
    public static readonly ServedArgument ChangesInThePage = new(
        "limit",
        ServedArgumentKind.WholeNumber,
        "How many changes to answer at once; left out, the scenario's own page size, and never more than this "
            + "host reads at once.",
        Optional: true);

    /// <summary>Which reload <c>world:reloads</c> answers from.</summary>
    public static readonly ServedArgument ReloadToStartAt = new(
        "from",
        ServedArgumentKind.WholeNumber,
        "Which reload to answer from, counted from the first this run had; left out, the oldest it still holds.",
        Optional: true);

    /// <summary>How many reloads <c>world:reloads</c> answers at once.</summary>
    public static readonly ServedArgument ReloadsInThePage = new(
        "limit",
        ServedArgumentKind.WholeNumber,
        "How many reloads to answer at once; left out, the scenario's own page size, and never more than this "
            + "host reads at once.",
        Optional: true);

    public static readonly ServedMethod Stop = new(
        "host:stop",
        [],
        "Ends the serve: the world answers the tick it is at, and nothing is served out of this run after that.");

    public static readonly ServedMethod FieldImage = new(
        "world:field-image",
        [StoreToDraw, ColumnToDraw],
        "Draws one column of a grid store into this run's folder as a picture and answers where that picture "
            + "is and the scale its colours stand for.");

    public static readonly ServedMethod Pause = new(
        "world:pause",
        [],
        "Holds a run a game host is playing at the tick it has finished and answers that tick; the run keeps "
            + "drawing and answering, and only another control lets it go on. A served world runs nothing on "
            + "its own and has nothing to hold.");

    public static readonly ServedMethod Query = new(
        "world:query",
        [StateToQuery, RowToStartAt, RowsInThePage],
        "Answers a page of the world's state as it stands: what was asked for, its shape, how much of it there "
            + "is in all and which row the next page starts at. State the world does not hold is refused.");

    public static readonly ServedMethod Reloads = new(
        "world:reloads",
        [ReloadToStartAt, ReloadsInThePage],
        "Answers a page of this run's content reloads, each with the tick it landed on, what became of it and "
            + "the fingerprint of the content it carried; one the world would not take says why the content "
            + "it had stays in use, with the faults the edit holds by pack, file and line.");

    public static readonly ServedMethod Resume = new(
        "world:resume",
        [],
        "Lets a run a game host has held go on from the tick it was held at and answers that tick. A served "
            + "world runs nothing on its own and so is never held.");

    public static readonly ServedMethod RunTo = new(
        "world:run-to",
        [TickToRunTo],
        "Runs the world on until it is at the tick asked for and answers that tick; a tick it is already past "
            + "is refused and nothing runs.");

    /// <summary>Which view <c>world:screenshot</c> pictures on its own.</summary>
    public static readonly ServedArgument ViewToPicture = new(
        "view",
        ServedArgumentKind.Text,
        "Which open view to draw on its own, as 'pack:name'; left out, the picture is of the window as it "
            + "stands and no frame is drawn for it.",
        Optional: true);

    /// <summary>How wide that view's picture is.</summary>
    public static readonly ServedArgument PictureWidth = new(
        "width",
        ServedArgumentKind.WholeNumber,
        "How wide the view's picture is in pixels, up to the renderer's limit on a side; needed with 'view' "
            + "and refused without it.",
        Optional: true);

    /// <summary>How tall that view's picture is.</summary>
    public static readonly ServedArgument PictureHeight = new(
        "height",
        ServedArgumentKind.WholeNumber,
        "How tall the view's picture is in pixels, up to the renderer's limit on a side; needed with 'view' "
            + "and refused without it.",
        Optional: true);

    /// <summary>Which bound action the pictured frame answers a press of.</summary>
    public static readonly ServedArgument ActionToPress = new(
        "press",
        ServedArgumentKind.Text,
        "Which bound action, as 'pack:name', to press the key of on the frame the picture is taken from, so "
            + "a picture can be of a run answering an input; left out, nothing is pressed. A game host alone "
            + "answers this: a served world has no window and no input to press.",
        Optional: true);

    public static readonly ServedMethod Screenshot = new(
        "world:screenshot",
        [ViewToPicture, PictureWidth, PictureHeight, ActionToPress],
        "Saves the picture a game host is showing into this run's folder, drawing no frame for it, and "
            + "answers where that picture is, how big it is, which view it is of and which frame and tick it "
            + "holds. Named a view and a size, it draws that one view alone at that size instead, leaving "
            + "the window's own views as they were. A world under 'econ serve' answers this only where "
            + "presentation views were handed in with it, and then only for a named view at a named size: a "
            + "serve has no window of its own to picture.");

    public static readonly ServedMethod SetTunable = new(
        "world:set-tunable",
        [TunableToSet, ValueTypeToSet, ValueToSet],
        "Sets one of the world's tunables for the next tick to run and answers where that set landed; a "
            + "tunable the world does not have, a value of the wrong kind or one outside its range is refused.");

    public static readonly ServedMethod Snapshot = new(
        "world:snapshot",
        [],
        "Writes the world as it stands into this run's folder and answers where that file is and what it holds.");

    public static readonly ServedMethod StateHash = new(
        "world:state-hash",
        [],
        "Answers the hash of the world's state as it stands, so two runs of the same requests can be compared.");

    public static readonly ServedMethod Step = new(
        "world:step",
        [],
        "Runs one tick and answers the tick the world reached.");

    public static readonly ServedMethod SubmitCommand = new(
        "world:submit-command",
        [CommandToSubmit, PayloadToSubmit],
        "Submits one command for the next tick to run and answers where it landed; a command type this world "
            + "does not register, or input that type cannot read, is refused.");

    public static readonly ServedMethod Watch = new(
        "world:watch",
        [StateToWatch],
        "Has the world watch one value from the next tick on, for as long as the run lasts, and answers which "
            + "change world:watched starts at to read only what this watch sees.");

    public static readonly ServedMethod Watched = new(
        "world:watched",
        [ChangeToStartAt, ChangesInThePage],
        "Answers a page of the changes this world's watches have seen, each with the tick and the system that "
            + "made it, what the value was and what it became.");

    /// <summary>Which widget of the screen a UI method reaches.</summary>
    public static readonly ServedArgument WidgetToReach = new(
        "widget",
        ServedArgumentKind.Text,
        "Which widget of the screen to reach, by the ID its screen gave it, which ui:tree answers as 'id'.");

    /// <summary>What <c>ui:type</c> types into that widget.</summary>
    public static readonly ServedArgument TextToType = new(
        "text",
        ServedArgumentKind.Text,
        "What to type into the widget: one character, or a whole input method's commit.");

    /// <summary>How far <c>ui:scroll</c> turns the wheel over that widget.</summary>
    public static readonly ServedArgument NotchesToTurn = new(
        "notches",
        ServedArgumentKind.WholeNumber,
        "How far the wheel turned, in notches; above zero turns away from the player, which moves content "
            + "back towards its top.");

    /// <summary>Which column <c>ui:sort</c> sorts that widget by.</summary>
    public static readonly ServedArgument ColumnToSortBy = new(
        "column",
        ServedArgumentKind.WholeNumber,
        "Which of the widget's columns to sort by, numbered from 0 in the order it shows them; a second sort "
            + "by the same column turns the order round.");

    /// <summary>Which widget of the screen <c>ui:tree</c> answers from.</summary>
    public static readonly ServedArgument WidgetToStartAt = new(
        "from",
        ServedArgumentKind.WholeNumber,
        "Which widget of the screen to answer from, counted from the screen itself; left out, the answer "
            + "starts at 0.",
        Optional: true);

    /// <summary>How many of them <c>ui:tree</c> answers at once.</summary>
    public static readonly ServedArgument WidgetsInThePage = new(
        "limit",
        ServedArgumentKind.WholeNumber,
        "How many widgets to answer at once; left out, the first 200 of the screen.",
        Optional: true);

    /// <summary>Which row of a widget whose content is rows <c>ui:tree</c> answers from.</summary>
    public static readonly ServedArgument RowOfAWidgetToStartAt = new(
        "fromRow",
        ServedArgumentKind.WholeNumber,
        "Which row of each widget whose content is rows to answer from, in that widget's own order; left "
            + "out, the rows it is showing.",
        Optional: true);

    /// <summary>How many rows of any one widget <c>ui:tree</c> answers at once.</summary>
    public static readonly ServedArgument RowsOfAWidgetInThePage = new(
        "rowLimit",
        ServedArgumentKind.WholeNumber,
        "How many rows of any one widget to answer at once; left out, 50.",
        Optional: true);

    public static readonly ServedMethod Click = new(
        "ui:click",
        [WidgetToReach],
        "Clicks one widget of the run's screen by ID: the pointer goes to the middle of what is visible of it "
            + "and the button goes down and up inside one frame, so whatever a player's click would reach it "
            + "reaches. Answers the widget, why the click did not reach it where it did not, and the frame it "
            + "was applied at; what it did is in the tree read after that frame.");

    public static readonly ServedMethod Focus = new(
        "ui:focus",
        [WidgetToReach],
        "Gives the keyboard to one widget of the run's screen by ID and answers whether it could take it. "
            + "Nothing is hit tested: the keyboard goes where the focus goes.");

    public static readonly ServedMethod Scroll = new(
        "ui:scroll",
        [WidgetToReach, NotchesToTurn],
        "Turns the wheel over one widget of the run's screen by ID. The notches walk up from whatever is "
            + "under that point exactly as a player's wheel does, so the innermost thing that can still "
            + "scroll takes them; the offset they moved is in the tree read after that frame.");

    public static readonly ServedMethod Sort = new(
        "ui:sort",
        [WidgetToReach, ColumnToSortBy],
        "Sorts one widget of the run's screen by one of its columns, by pressing that column's header "
            + "through the pointer. The new column, direction and row order are in the tree read after that "
            + "frame.");

    public static readonly ServedMethod Tree = new(
        "ui:tree",
        [WidgetToStartAt, WidgetsInThePage, RowOfAWidgetToStartAt, RowsOfAWidgetInThePage],
        "Answers a page of the screen the run is showing as its widget tree: the frame it was taken at, how "
            + "many widgets there are in all, which widget the next page starts at, and for each one its ID, "
            + "its kind, what it says, where it was laid out, whether it is shown, turned off or holding the "
            + "keyboard, the rows it carries where its content is rows, and what its own kind reports about "
            + "it. A world under 'econ serve' answers this only where a screen was handed in with it.");

    public static readonly ServedMethod Type = new(
        "ui:type",
        [WidgetToReach, TextToType],
        "Types into one widget of the run's screen by ID: it is given the keyboard first, as a press on it "
            + "would, and the text then reaches it along the path a typed key takes, so the field's own "
            + "caret, selection and refusals are the ones a player gets. The text is in the tree read after "
            + "that frame.");

    public static readonly ServedMethod Tick = new(
        "world:tick",
        [],
        "Answers the tick the world is sitting at and, once a tick has failed, the fault, without moving it.");

    /// <summary>
    /// The methods a world under <c>econ serve</c> answers, in the order a request name sorts in, as the
    /// host's own table is ordered. <see cref="Screenshot"/> is not among them: a serve answers it only
    /// where presentation views were handed in with the world, which the <c>econ</c> binary hands none of.
    /// </summary>
    public static readonly IReadOnlyList<ServedMethod> OfAServedWorld =
    [
        Stop,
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
        Watch,
        Watched,
    ];

    /// <summary>Every method a client may ask for, in that same order.</summary>
    public static readonly IReadOnlyList<ServedMethod> All =
    [
        Stop,
        Click,
        Focus,
        Scroll,
        Sort,
        Tree,
        Type,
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
        Watch,
        Watched,
    ];

    /// <summary>Every method's name, for naming them all in one line.</summary>
    public static readonly string[] Names = [.. All.Select(method => method.Name)];

    /// <summary>The names a served world answers, for asking each of them of one.</summary>
    public static readonly string[] NamesAServedWorldAnswers =
        [.. OfAServedWorld.Select(method => method.Name)];

    /// <summary>The method of this name, or null where the control API has no such method.</summary>
    public static ServedMethod? Named(string name) =>
        All.FirstOrDefault(method => string.Equals(method.Name, name, StringComparison.Ordinal));
}
