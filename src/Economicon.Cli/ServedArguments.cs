// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What the control API's methods take: every argument a request may carry, with the sentence
/// <c>econ call</c> prints beside it. A type of its own rather than a second file of
/// <see cref="ServedMethods"/>, because the methods are built out of these and static fields of one type
/// spread over two files are initialized in whichever order the compiler read the files in.
/// </summary>
internal static class ServedArguments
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
}
