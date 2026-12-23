// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One thing the keyboard can do to a screen, whichever key a pack bound it to: move the focus between
/// widgets, move inside the widget that holds it, act on that widget or leave it. A host turns the actions a
/// frame's bindings resolved into these (<see cref="NavigationActions"/>) and tells the screen
/// (<see cref="WidgetTree.Navigate"/>), so the interface never learns which key was pressed.
/// </summary>
/// <remarks>
/// A closed set, as the keyboard's own keys are: a mod moves these onto other keys by patching the pack that
/// binds them, and a widget kind a mod registers answers the same actions the engine's kinds do. An action a
/// pack names that is not one of these is not navigation and reaches the game as any other action does.
/// </remarks>
public enum NavigationAction
{
    /// <summary>To the next widget of the screen that takes the focus, which is Tab.</summary>
    FocusTheNext,

    /// <summary>The other way along that order, which is Shift and Tab.</summary>
    FocusThePrevious,

    /// <summary>One row, one line or one cell up inside the widget that holds the focus.</summary>
    MoveUp,

    /// <summary>One row, one line or one cell down inside it.</summary>
    MoveDown,

    /// <summary>One cell or one tab to the left inside it.</summary>
    MoveLeft,

    /// <summary>One cell or one tab to the right inside it.</summary>
    MoveRight,

    /// <summary>To the first row, cell or tab of the widget that holds the focus.</summary>
    MoveToTheFirst,

    /// <summary>To its last one.</summary>
    MoveToTheLast,

    /// <summary>Up by as much of the widget as its own box shows at once.</summary>
    MoveUpAPage,

    /// <summary>Down by as much as its box shows at once.</summary>
    MoveDownAPage,

    /// <summary>Does what a click on the focused widget does: presses it, toggles it or sorts by it.</summary>
    Activate,

    /// <summary>Leaves what the focused widget is in the middle of, which is Escape.</summary>
    Cancel,
}
