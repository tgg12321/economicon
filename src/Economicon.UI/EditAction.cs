// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One thing the keyboard does to the text a field holds that moving about a screen has no name for:
/// selecting with the arrows, stepping over whole words, deleting, and the clipboard. Plain Left, Right, Home
/// and End reach a field as the navigation moves of the same name (<see cref="NavigationAction.MoveLeft"/> and
/// its neighbours), because inside a field one character is what one step left means.
/// </summary>
/// <remarks>
/// A closed set beside <see cref="NavigationAction"/>, and read the same way: a host resolves a frame's
/// bindings, looks each action ID up in <see cref="EditActions"/>, and tells the screen what came back, so the
/// interface never learns which key was pressed and every one of these keys lives in the pack that binds it.
/// </remarks>
public enum EditAction
{
    /// <summary>Selects one character to the left of the caret, or unselects one on the right.</summary>
    ExtendLeft,

    /// <summary>The same the other way.</summary>
    ExtendRight,

    /// <summary>The caret to the start of the word before it.</summary>
    MoveWordLeft,

    /// <summary>The caret to the start of the word after it.</summary>
    MoveWordRight,

    /// <summary>Selects as far as the start of the word before the caret.</summary>
    ExtendWordLeft,

    /// <summary>Selects as far as the start of the word after it.</summary>
    ExtendWordRight,

    /// <summary>Selects everything from the caret back to the start of the text.</summary>
    ExtendToTheFirst,

    /// <summary>Selects everything from the caret on to the end of it.</summary>
    ExtendToTheLast,

    /// <summary>Takes the selection, or the character before the caret, which is Backspace.</summary>
    DeleteBack,

    /// <summary>Takes the selection, or the character after the caret, which is Delete.</summary>
    DeleteForward,

    /// <summary>Selects the whole of the text.</summary>
    SelectAll,

    /// <summary>Puts the selection on the clipboard.</summary>
    Copy,

    /// <summary>Puts it there and takes it out of the field.</summary>
    Cut,

    /// <summary>Puts what is on the clipboard in where the caret stands.</summary>
    Paste,
}
