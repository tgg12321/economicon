// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:text-field</c> kind: one line of text inside a face of its own, with the selection behind
/// the characters it covers and the caret where it stands while the field holds the keyboard. The pointer
/// places the caret and drags a selection out; Escape leaves the field.
/// </summary>
internal sealed class TextFieldType() : WidgetType(WidgetTree.TextField)
{
    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var field = tree.StateOf<TextFieldWidget>(widget);
        field.LayOut(tree.ContentBoxOf(widget).Width);
        return 1;
    }

    protected internal override void WriteDrawList(
        WidgetTree tree, int widget, UiDrawList list, WidgetLooks looks)
    {
        var field = tree.StateOf<TextFieldWidget>(widget);
        var glyphs = field.Glyphs;
        var focused = tree.IsFocused(widget);
        var looksLikeThis = looks.TextField;
        var quads = 1 + (field.Editable.HasSelection ? 1 : 0) + (ACaretIsDrawn(focused, looksLikeThis) ? 1 : 0);
        ThrowIfThereIsNoRoom(list, quads, glyphs.Length);

        // Text wider than the field hangs out of its box, so the field cuts it at its own edges rather than
        // at the clip of whatever container it sits in.
        var box = tree.ContentBoxOf(widget);
        list.ClipTo(tree.ClipOf(widget).IntersectedWith(tree.RectangleOf(widget)));
        list.AddQuad(
            tree.RectangleOf(widget),
            field.Enabled ? looksLikeThis.Background : looksLikeThis.DisabledBackground);
        if (field.Editable.HasSelection)
        {
            list.AddQuad(TheSelectionIn(field, box), looksLikeThis.Selection);
        }

        if (glyphs.Length > 0)
        {
            // The run's own area is what the clip is judged against, so it covers the whole text: a field
            // scrolled on by a few characters starts its run left of its box and must not be dropped for it.
            list.AddGlyphRun(
                new LaidOutRect(
                    box.X - field.Editable.ScrollInPixels, box.Y, field.TextWidth, box.Height),
                field.PixelSize,
                field.Enabled ? looksLikeThis.Text : looksLikeThis.DisabledText,
                glyphs);
        }

        if (ACaretIsDrawn(focused, looksLikeThis))
        {
            list.AddQuad(TheCaretIn(field, box, looksLikeThis.CaretThickness), looksLikeThis.Caret);
        }
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) =>
        tree.StateOf<TextFieldWidget>(widget).Enabled;

    protected internal override bool TakesFocus(WidgetTree tree, int widget) =>
        tree.StateOf<TextFieldWidget>(widget).Enabled;

    // While a field holds the keyboard every key is the field's: a letter is text to type and not a command.
    protected internal override bool TakesTheKeyboard(WidgetTree tree, int widget) => true;

    /// <summary>
    /// Escape leaves the field, which gives the keyboard back to the screen behind it. Every other
    /// navigation action is left to the host: what the caret keys and the clipboard keys do to a field is
    /// the keyboard's own business and reaches the field as text events and edits.
    /// </summary>
    protected internal override bool Navigate(WidgetTree tree, int widget, NavigationAction action)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (action != NavigationAction.Cancel)
        {
            return false;
        }

        tree.StateOf<TextFieldWidget>(widget).StopSelecting();
        tree.FocusNothing();
        return true;
    }

    /// <summary>
    /// The press itself, every frame it is held and the frame it comes up in: the first of those places the
    /// caret where it landed, or selects a word when it is a second press inside the double-click time, each
    /// after it drags the selection out to where the pointer is now, and the release ends the drag.
    /// </summary>
    protected internal override void TakeThePointer(
        WidgetTree tree, int widget, PointerFrame frame, WidgetLooks looks)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var field = tree.StateOf<TextFieldWidget>(widget);

        // A field that lost the keyboard under the player's hands is no longer being typed in, so whatever
        // the pointer is still doing is not a selection of its own.
        if (!tree.IsFocused(widget))
        {
            field.StopSelecting();
            return;
        }

        var at = WhereInTheTextThePointerIs(tree, widget, field, frame);
        if (field.IsSelecting)
        {
            field.Editable.PlaceTheCaretAt(at, field.Face, field.PixelSize, extendingTheSelection: true);
        }
        else if (ASecondPressInTime(field, frame, looks.TextField))
        {
            field.Editable.SelectTheWordAt(at, field.Face, field.PixelSize);
            field.StartSelecting(frame.AtMilliseconds);
        }
        else
        {
            field.Editable.PlaceTheCaretAt(at, field.Face, field.PixelSize, extendingTheSelection: false);
            field.StartSelecting(frame.AtMilliseconds);
        }

        if (!frame.IsDown)
        {
            field.StopSelecting();
        }
    }

    protected internal override bool StartLayout(WidgetTree tree, int widget)
    {
        var field = tree.StateOf<TextFieldWidget>(widget);
        if (!tree.IsFocused(widget))
        {
            field.StopSelecting();
        }

        return field.Stale(tree.ContentBoxOf(widget).Width);
    }

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<TextFieldWidget>(widget).MakeStale();

    private static bool ACaretIsDrawn(bool focused, TextFieldLooks looks) =>
        focused && looks.CaretThickness > 0;

    // Where the pointer is along the whole text, in the logical units the text is laid out in: the pixels
    // from the field's left edge turned back into logical units, and then as far on again as the text is
    // scrolled, because the text starts that far left of the field.
    private static int WhereInTheTextThePointerIs(
        WidgetTree tree, int widget, TextFieldWidget field, PointerFrame frame)
    {
        var box = tree.PixelsOf(tree.ContentBoxOf(widget));
        return tree.LogicalAt(frame.XInPixels - box.X) + field.Editable.ScrollInPixels;
    }

    // A press close enough behind the last one to be a double click. A field pressed for the first time has
    // no press behind it at all, so the clock starting wherever the host likes is no double click.
    private static bool ASecondPressInTime(TextFieldWidget field, PointerFrame frame, TextFieldLooks looks) =>
        field.PressedAtMilliseconds is { } pressed
        && frame.AtMilliseconds - pressed <= looks.DoubleClickMilliseconds;

    private static LaidOutRect TheSelectionIn(TextFieldWidget field, LaidOutRect box)
    {
        var text = field.Editable.Text;
        var from = TextLayout.PenAfter(text[..field.Editable.SelectionFrom], field.Face, field.PixelSize);
        var to = TextLayout.PenAfter(text[..field.Editable.SelectionTo], field.Face, field.PixelSize);
        return new LaidOutRect(
            box.X + from - field.Editable.ScrollInPixels, box.Y, to - from, box.Height);
    }

    // The caret keeps its whole line inside the field: a caret at the end of text wider than the field
    // stands exactly on the field's right edge, and a line drawn from there would fall outside it.
    private static LaidOutRect TheCaretIn(TextFieldWidget field, LaidOutRect box, int thickness)
    {
        var caret = field.Editable.CaretInPixels(field.Face, field.PixelSize)
            - field.Editable.ScrollInPixels;
        var furthest = Math.Max(0, box.Width - thickness);
        return new LaidOutRect(box.X + Math.Clamp(caret, 0, furthest), box.Y, thickness, box.Height);
    }

    // Room for the whole field is checked before any of it is written, so a list too small leaves no
    // half-written frame behind.
    private static void ThrowIfThereIsNoRoom(UiDrawList list, int quads, int glyphs)
    {
        var runs = glyphs > 0 ? 1 : 0;
        if (list.RoomForQuads >= quads && list.RoomForGlyphRuns >= runs && list.RoomForGlyphs >= glyphs)
        {
            return;
        }

        throw new ArgumentException(
            string.Format(
                CultureInfo.InvariantCulture,
                "The draw list has room for {0} more quads, {1} more glyph runs and {2} more glyphs, and "
                    + "this field needs {3}, {4} and {5}.",
                list.RoomForQuads,
                list.RoomForGlyphRuns,
                list.RoomForGlyphs,
                quads,
                runs,
                glyphs),
            nameof(list));
    }
}
