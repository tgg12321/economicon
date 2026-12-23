// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// One thing the keyboard did during a frame, read back from <see cref="InputState.EventAt"/> in the order it
/// happened. Its <see cref="Text"/> is a window on the frame's own buffer, so it is good until the next frame
/// begins, as the rest of an <see cref="InputState"/> is.
/// </summary>
public readonly ref struct InputEvent
{
    internal InputEvent(InputEventKind kind, ReadOnlySpan<char> text, Key key, int caret, int replaced)
    {
        Kind = kind;
        Text = text;
        Key = key;
        CompositionCaret = caret;
        CompositionReplaced = replaced;
    }

    /// <summary>Which of the four things it was.</summary>
    public InputEventKind Kind { get; }

    /// <summary>
    /// The text of a <see cref="InputEventKind.TypedText"/> or <see cref="InputEventKind.Composition"/> event,
    /// and empty for a key.
    /// </summary>
    public ReadOnlySpan<char> Text { get; }

    /// <summary>
    /// The key of a <see cref="InputEventKind.KeyPress"/> or <see cref="InputEventKind.KeyRepeat"/> event, and
    /// <see cref="Key.Unknown"/> for text.
    /// </summary>
    public Key Key { get; }

    /// <summary>
    /// Where in a composition new typing goes, in characters, as the input method said it; -1 when it said
    /// nothing, which is also what a key or typed text reads.
    /// </summary>
    public int CompositionCaret { get; }

    /// <summary>
    /// How many characters of a composition new typing replaces, as the input method said it; -1 when it said
    /// nothing, which is also what a key or typed text reads.
    /// </summary>
    public int CompositionReplaced { get; }
}
