// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The methods a run showing a screen answers, and the arguments each takes: the tree read as data, and a
/// click, a focus move, a navigation action, an editing action, typed text, a scroll and a sort. A type of
/// its own rather than
/// more of <see cref="ServedMethods"/>, because one type's static fields may not be split across files and
/// be sure of their order; <see cref="ServedMethods.All"/> holds these beside the world's own, so an agent
/// reaching a hosted screen needs no list of its own (.claude/rules/visibility.md: screens are data).
/// </summary>
internal static class ServedScreen
{
    /// <summary>Which widget of the screen a UI method reaches.</summary>
    public static readonly ConsoleArgument WidgetToReach = new(
        "widget",
        ConsoleArgumentKind.Text,
        "Which widget of the screen to reach, by the ID its screen gave it, which ui:tree answers as 'id'.");

    /// <summary>What <c>ui:type</c> types into that widget.</summary>
    public static readonly ConsoleArgument TextToType = new(
        "text",
        ConsoleArgumentKind.Text,
        "What to type into the widget: one character, or a whole input method's commit.");

    /// <summary>How far <c>ui:scroll</c> turns the wheel over that widget.</summary>
    public static readonly ConsoleArgument NotchesToTurn = new(
        "notches",
        ConsoleArgumentKind.WholeNumber,
        "How far the wheel turned, in notches; above zero turns away from the player, which moves content "
            + "back towards its top.");

    /// <summary>Which column <c>ui:sort</c> sorts that widget by.</summary>
    public static readonly ConsoleArgument ColumnToSortBy = new(
        "column",
        ConsoleArgumentKind.WholeNumber,
        "Which of the widget's columns to sort by, numbered from 0 in the order it shows them; a second sort "
            + "by the same column turns the order round.");

    /// <summary>Which navigation action <c>ui:navigate</c> fires.</summary>
    public static readonly ConsoleArgument ActionToFire = new(
        "action",
        ConsoleArgumentKind.Text,
        "Which navigation action the keyboard fired, by its own ID: economicon.ui:focus-the-next and "
            + "economicon.ui:focus-the-previous move the keyboard between widgets, and move-up, move-down, "
            + "move-left, move-right, move-to-the-first, move-to-the-last, move-up-a-page, move-down-a-page, "
            + "activate and cancel are the focused widget's own. A key is never named: which key fires an "
            + "action is the pack's to say.");

    /// <summary>Which editing action <c>ui:edit</c> fires.</summary>
    public static readonly ConsoleArgument ActionToEdit = new(
        "action",
        ConsoleArgumentKind.Text,
        "Which editing action the keyboard fired, by its own ID: economicon.ui:select-all, delete-back, "
            + "delete-forward, copy, cut, paste, extend-left, extend-right, extend-word-left, "
            + "extend-word-right, extend-to-the-first, extend-to-the-last, move-word-left and "
            + "move-word-right. Select all and then delete-back empties a field, which is the only way to "
            + "take back what was typed into one. A key is never named: which key fires an action is the "
            + "pack's to say.");

    /// <summary>Which widget of the screen <c>ui:tree</c> answers from.</summary>
    public static readonly ConsoleArgument WidgetToStartAt = new(
        "from",
        ConsoleArgumentKind.WholeNumber,
        "Which widget of the screen to answer from, counted from the screen itself; left out, the answer "
            + "starts at 0.",
        Optional: true);

    /// <summary>How many of them <c>ui:tree</c> answers at once.</summary>
    public static readonly ConsoleArgument WidgetsInThePage = new(
        "limit",
        ConsoleArgumentKind.WholeNumber,
        "How many widgets to answer at once; left out, the first 200 of the screen.",
        Optional: true);

    /// <summary>Which row of a widget whose content is rows <c>ui:tree</c> answers from.</summary>
    public static readonly ConsoleArgument RowOfAWidgetToStartAt = new(
        "fromRow",
        ConsoleArgumentKind.WholeNumber,
        "Which row of each widget whose content is rows to answer from, in that widget's own order; left "
            + "out, the rows it is showing.",
        Optional: true);

    /// <summary>How many rows of any one widget <c>ui:tree</c> answers at once.</summary>
    public static readonly ConsoleArgument RowsOfAWidgetInThePage = new(
        "rowLimit",
        ConsoleArgumentKind.WholeNumber,
        "How many rows of any one widget to answer at once; left out, 50.",
        Optional: true);

    public static readonly ConsoleEntry Click = new(
        "ui:click",
        [WidgetToReach],
        "Clicks one widget of the run's screen by ID: the pointer goes to the middle of what is visible of it "
            + "and the button goes down and up inside one frame, so whatever a player's click would reach it "
            + "reaches. Answers the widget, why the click did not reach it where it did not, and the frame it "
            + "was applied at; what it did is in the tree read after that frame.");

    public static readonly ConsoleEntry Focus = new(
        "ui:focus",
        [WidgetToReach],
        "Gives the keyboard to one widget of the run's screen by ID and answers whether it could take it. "
            + "Nothing is hit tested: the keyboard goes where the focus goes.");

    public static readonly ConsoleEntry Edit = new(
        "ui:edit",
        [ActionToEdit],
        "Fires one editing action on the run's screen, which is what a key bound to selecting, deleting or "
            + "the clipboard does to the text a field holds. No widget is named: the action goes wherever "
            + "the keyboard is, so give the field the keyboard with ui:focus first. Answers the action, the "
            + "widget that answered it or nothing where none did, and the frame it was applied at; the text "
            + "it left is in the tree read after that frame. The clipboard copy, cut and paste go through "
            + "is the control API's own and not the PC's.");

    public static readonly ConsoleEntry Navigate = new(
        "ui:navigate",
        [ActionToFire],
        "Fires one navigation action on the run's screen, which is what a key of the keyboard does to it. No "
            + "widget is named: the action goes wherever the keyboard is. Answers the action, the widget that "
            + "answered it or nothing where none did, and the frame it was applied at; what it did is in the "
            + "tree read after that frame.");

    public static readonly ConsoleEntry Scroll = new(
        "ui:scroll",
        [WidgetToReach, NotchesToTurn],
        "Turns the wheel over one widget of the run's screen by ID. The notches walk up from whatever is "
            + "under that point exactly as a player's wheel does, so the innermost thing that can still "
            + "scroll takes them; the offset they moved is in the tree read after that frame.");

    public static readonly ConsoleEntry Sort = new(
        "ui:sort",
        [WidgetToReach, ColumnToSortBy],
        "Sorts one widget of the run's screen by one of its columns, by pressing that column's header "
            + "through the pointer. The new column, direction and row order are in the tree read after that "
            + "frame.");

    public static readonly ConsoleEntry Tree = new(
        "ui:tree",
        [WidgetToStartAt, WidgetsInThePage, RowOfAWidgetToStartAt, RowsOfAWidgetInThePage],
        "Answers a page of the screen the run is showing as its widget tree: the frame it was taken at, how "
            + "many widgets there are in all, which widget the next page starts at, and for each one its ID, "
            + "its kind, what it says, where it was laid out, whether it is shown, turned off or holding the "
            + "keyboard, the rows it carries where its content is rows, and what its own kind reports about "
            + "it. A world under 'econ serve' answers this only where a screen was handed in with it.");

    public static readonly ConsoleEntry Type = new(
        "ui:type",
        [WidgetToReach, TextToType],
        "Types into one widget of the run's screen by ID: it is given the keyboard first, as a press on it "
            + "would, and the text then reaches it along the path a typed key takes, so the field's own "
            + "caret, selection and refusals are the ones a player gets. The text is in the tree read after "
            + "that frame.");

    /// <summary>Every method a run showing a screen answers, in the order a request name sorts in.</summary>
    public static readonly IReadOnlyList<ConsoleEntry> Methods =
        [Click, Edit, Focus, Navigate, Scroll, Sort, Tree, Type];
}
