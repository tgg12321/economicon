// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;

namespace Economicon.UI;

// The text side of the keyboard: the characters the system made of the keys, an input method's composition,
// and the edits a pack put on keys that navigating a screen has no name for. Each reaches the one widget that
// holds the keyboard and no other, because the player is typing into that widget and nothing else.
public sealed partial class WidgetTree
{
    /// <summary>
    /// Tells this screen that the system made text of the player's keys, and answers the widget that took it
    /// or <see cref="NoWidget"/> when none did. A host calls this once per text event of a frame, in the
    /// order they happened, so typing <c>a</c>, pressing Left and typing <c>b</c> leaves <c>ba</c>.
    /// </summary>
    /// <param name="text">What was typed: one character, or a whole input method's commit.</param>
    public int Type(ReadOnlySpan<char> text) =>
        TheKindBeingTypedIn(out var widget) is { } kind && kind.Type(this, widget, text) ? widget : NoWidget;

    /// <summary>
    /// Tells it what an input method has composed so far, which replaces whatever that method last composed.
    /// Empty text ends the composition and leaves none of it in the widget.
    /// </summary>
    /// <param name="text">The composition so far, as the method sent it.</param>
    /// <param name="caret">
    /// Where in it new typing goes, in UTF-16 units, or -1 when the method said nothing.
    /// </param>
    public int Compose(ReadOnlySpan<char> text, int caret) =>
        TheKindBeingTypedIn(out var widget) is { } kind && kind.Compose(this, widget, text, caret)
            ? widget
            : NoWidget;

    /// <summary>
    /// Tells it that an editing action fired, and answers the widget that answered it. A host turns each of a
    /// frame's key events into one of these (<see cref="EditActions"/>) and calls this once per event, in the
    /// order they happened, the system's own repeats of a held key among them.
    /// </summary>
    /// <param name="action">What the key the player pressed is bound to do to the text.</param>
    /// <param name="clipboard">The host's clipboard, which copying, cutting and pasting go through.</param>
    /// <exception cref="ArgumentNullException"><paramref name="clipboard"/> is null.</exception>
    public int Edit(EditAction action, Clipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(clipboard);

        return TheKindBeingTypedIn(out var widget) is { } kind
            && kind.Edit(this, widget, action, clipboard)
                ? widget
                : NoWidget;
    }

    // Text and edits are for the widget that reads the keyboard itself, and nothing else: a list or a button
    // holding the focus is navigated by keys, never typed into, so a stray text event never changes one.
    private WidgetType? TheKindBeingTypedIn(out int widget)
    {
        widget = Focused;
        if (widget != NoWidget)
        {
            // Only a kind of its own answers that it takes the focus, so a focused widget has one.
            var kind = _types.TypeOf(_widgets[widget].Kind)!;
            if (kind.TakesTheKeyboard(this, widget))
            {
                return kind;
            }
        }

        widget = NoWidget;
        return null;
    }
}
