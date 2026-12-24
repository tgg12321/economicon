// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

// What a reader of the screen asks every widget, whatever kind it is: what it says and whether it is turned
// on. Each is the kind's answer, so a kind a mod registers is read by the same two calls as the engine's own.
public sealed partial class WidgetTree
{
    /// <summary>
    /// What a widget says: the label of a button or a checkbox, the run a text widget lays out, the text in a
    /// field, the note of a tooltip. Nothing for a container, and nothing for a kind whose content is rows.
    /// The run belongs to the widget and is good only until it is next changed.
    /// </summary>
    public ReadOnlySpan<char> TextOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        var type = _types.TypeOf(_widgets[widget].Kind);
        return type is null ? default : type.TextOf(this, widget);
    }

    /// <summary>
    /// Whether a widget is turned on, so that the pointer and the keyboard reach it. A kind that cannot be
    /// turned off is always on, and so is a container.
    /// </summary>
    public bool IsEnabled(int widget)
    {
        ThrowIfNotAWidget(widget);
        var type = _types.TypeOf(_widgets[widget].Kind);
        return type is null || type.IsEnabled(this, widget);
    }
}
