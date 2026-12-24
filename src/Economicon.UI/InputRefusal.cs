// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Why an input named by widget ID did not reach the widget. An agent drives a screen it cannot see, so a
/// refused input says which reason it was and not only that nothing happened.
/// </summary>
public enum InputRefusal
{
    /// <summary>The input reached the widget.</summary>
    None,

    /// <summary>This screen has no widget of that ID.</summary>
    NoSuchWidget,

    /// <summary>
    /// The screen is not showing the widget at all, because the tab it sits under is not the chosen one.
    /// </summary>
    Hidden,

    /// <summary>
    /// The widget is turned off, which its own state says: a disabled widget takes neither the pointer nor
    /// the keyboard.
    /// </summary>
    Disabled,

    /// <summary>
    /// Another widget is drawn over the point the pointer would be put at, or a scroll container has clipped
    /// the whole widget out of sight, so a real pointer could not reach it either.
    /// </summary>
    Covered,

    /// <summary>The widget's kind answers no pointer, so a click on it would be no click: a label.</summary>
    TakesNoPointer,

    /// <summary>The keyboard cannot be given to the widget's kind at all: a label, or a container.</summary>
    TakesNoFocus,

    /// <summary>
    /// The widget takes the keyboard but reads no text from it: a button or a list is navigated by keys,
    /// never typed into.
    /// </summary>
    TakesNoKeyboard,

    /// <summary>
    /// Neither the widget's own kind nor anything holding it scrolls, so a wheel turned over it would move
    /// nothing: a button on a screen that is no taller than itself.
    /// </summary>
    TakesNoWheel,

    /// <summary>
    /// The widget shows no column header to press, so no column of it can be sorted: a list, or a table
    /// built without a header strip.
    /// </summary>
    TakesNoSort,
}
