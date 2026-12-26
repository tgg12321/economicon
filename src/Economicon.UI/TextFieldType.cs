// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:text-field</c> kind: one line of text inside a face of its own, with the selection behind
/// the characters it covers, a line under whatever an input method is still composing, and the caret where it
/// stands while the field holds the keyboard. The pointer places the caret and drags a selection out; Escape
/// leaves the field. Every colour and thickness of it is the resolved style of its kind
/// (<see cref="WidgetTree.StyleOf"/>), falling back on the engine's neutral look.
/// </summary>
/// <remarks>
/// Registered under <c>engine:number-field</c> as well, because a number field is typed in, pointed at and
/// drawn exactly as this is: all that is its own lives in the state behind it
/// (<see cref="NumberFieldWidget"/>), whose refused number this paints the field's face by.
/// </remarks>
/// <param name="id">Which of the two field kinds this instance is registered as.</param>
internal sealed partial class TextFieldType(NamespacedId id) : WidgetType(id)
{
    // The fields a fault about a number field's range points at, as a layout file writes them.
    private const string WholeRangeField = "wholeRange";

    private const string StepRangeField = "stepRange";

    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var field = tree.StateOf<TextFieldWidget>(widget);
        field.LayOut(tree.ContentBoxOf(widget).Width, tree.Face);
        return 1;
    }

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        var field = tree.StateOf<TextFieldWidget>(widget);
        var glyphs = field.Glyphs;
        ref readonly var style = ref tree.StyleOf(widget);
        var thickness = style.Thickness ?? NeutralLook.FieldLineThickness;
        var caret = tree.IsFocused(widget) && thickness > 0;
        var composing = field.Editable.IsComposing && thickness > 0;
        var quads = 1 + (field.Editable.HasSelection ? 1 : 0) + (caret ? 1 : 0) + (composing ? 1 : 0);

        // The ink for the characters the selection covers, where the style keeps one and anything is
        // selected. That splits the text into three runs at most - before the selection, inside it, after it
        // - and the room for all three is taken even where a boundary run turns out to hold no glyph, so
        // nothing is written before it is known to fit.
        var picked = PickedInkOf(field, style);
        ThrowIfThereIsNoRoom(list, quads, picked, glyphs.Length);

        // Text wider than the field hangs out of its box, so the field cuts it at its own edges rather than
        // at the clip of whatever container it sits in.
        var box = tree.ContentBoxOf(widget);
        list.ClipTo(tree.ClipOf(widget).IntersectedWith(tree.RectangleOf(widget)));
        list.AddQuad(tree.RectangleOf(widget), TheFaceOf(field, style));
        if (field.Editable.HasSelection)
        {
            list.AddQuad(TheSelectionIn(field, box), style.Accent ?? NeutralLook.SelectedRow);
        }

        if (glyphs.Length > 0)
        {
            WriteTheText(field, box, style, picked, list);
        }

        if (composing)
        {
            list.AddQuad(
                TheCompositionIn(field, box, thickness), style.Composition ?? NeutralLook.Composition);
        }

        if (caret)
        {
            list.AddQuad(TheCaretIn(field, box, thickness), style.Caret ?? NeutralLook.Caret);
        }
    }

    protected internal override void WriteShownText(WidgetTree tree, int widget, ShownText into)
    {
        var field = tree.StateOf<TextFieldWidget>(widget);
        into.Add(field.Editable.Text, field.PixelSize, theStyleSizesIt: false);
    }

    protected internal override ReadOnlySpan<char> TextOf(WidgetTree tree, int widget) =>
        tree.StateOf<TextFieldWidget>(widget).Editable.Text;

    protected internal override bool IsEnabled(WidgetTree tree, int widget) =>
        tree.StateOf<TextFieldWidget>(widget).Enabled;

    /// <summary>
    /// Reports where the caret sits, what is selected, in characters from the start of the field, and
    /// whether what the field holds is refused, which is the one thing about a field that is drawn and not
    /// said. The text itself is already what the widget says. An empty selection has both ends at the caret.
    /// </summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        var field = tree.StateOf<TextFieldWidget>(widget);
        state.Write("caret", field.Editable.Caret);
        state.Write("selectionFrom", field.Editable.SelectionFrom);
        state.Write("selectionTo", field.Editable.SelectionTo);
        state.Write("refused", field.Refused);
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) =>
        tree.StateOf<TextFieldWidget>(widget).Enabled;

    protected internal override bool BlocksPointer(WidgetTree tree, int widget) => true;

    protected internal override bool TakesFocus(WidgetTree tree, int widget) =>
        tree.StateOf<TextFieldWidget>(widget).Enabled;

    // While a field holds the keyboard every key is the field's: a letter is text to type and not a command.
    protected internal override bool TakesTheKeyboard(WidgetTree tree, int widget) => true;

    /// <summary>
    /// The plain arrows and Home and End move the caret, one character or one end of the text at a time, and
    /// Escape leaves the field and gives the keyboard back to the screen behind it. Up, down and the page
    /// keys are nothing to one line of text, so they are left to whatever holds the field.
    /// </summary>
    protected internal override bool Navigate(WidgetTree tree, int widget, NavigationAction action)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var field = tree.StateOf<TextFieldWidget>(widget);
        switch (action)
        {
            case NavigationAction.Cancel:
                field.StopSelecting();
                field.Editable.AbandonTheComposition();
                tree.FocusNothing();
                return true;
            case NavigationAction.MoveLeft:
                return TheCaretMoves(field, CaretStep.Left, extendingTheSelection: false);
            case NavigationAction.MoveRight:
                return TheCaretMoves(field, CaretStep.Right, extendingTheSelection: false);
            case NavigationAction.MoveToTheFirst:
                return TheCaretMoves(field, CaretStep.ToTheStart, extendingTheSelection: false);
            case NavigationAction.MoveToTheLast:
                return TheCaretMoves(field, CaretStep.ToTheEnd, extendingTheSelection: false);
            default:
                return false;
        }
    }

    /// <summary>
    /// The text the system made of the keys goes in where the caret stands. It arrives over whatever an input
    /// method was composing, because that is how a method commits: its own text event replaces the
    /// composition the field was showing.
    /// </summary>
    protected internal override bool Type(WidgetTree tree, int widget, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var editable = tree.StateOf<TextFieldWidget>(widget).Editable;
        editable.AbandonTheComposition();
        editable.Insert(text);
        return true;
    }

    /// <summary>What a method is composing is shown in the field, as the characters it will become.</summary>
    protected internal override bool Compose(
        WidgetTree tree, int widget, ReadOnlySpan<char> text, int caret)
    {
        ArgumentNullException.ThrowIfNull(tree);

        tree.StateOf<TextFieldWidget>(widget).Editable.Compose(text, caret);
        return true;
    }

    /// <summary>
    /// Selecting with the arrows, the word steps, Backspace and Delete, select all and the clipboard: every
    /// one of them is the field's, whichever key the player's bindings put it on.
    /// </summary>
    protected internal override bool Edit(
        WidgetTree tree, int widget, EditAction action, Clipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(clipboard);

        var field = tree.StateOf<TextFieldWidget>(widget);
        var editable = field.Editable;

        // An input method composes against the text as it stands, so any edit of the player's own ends the
        // composition first rather than editing half of it.
        editable.AbandonTheComposition();
        if (WhereTheCaretGoes(action) is var (step, extending))
        {
            return TheCaretMoves(field, step, extending);
        }

        switch (action)
        {
            case EditAction.DeleteBack:
                editable.DeleteBack();
                return true;
            case EditAction.DeleteForward:
                editable.DeleteForward();
                return true;
            case EditAction.SelectAll:
                editable.SelectAll();
                return true;
            case EditAction.Copy:
                editable.Copy(clipboard);
                return true;
            case EditAction.Cut:
                editable.Cut(clipboard);
                return true;
            case EditAction.Paste:
                editable.Paste(clipboard);
                return true;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, "No editing action has that value.");
        }
    }

    /// <summary>
    /// The press itself, every frame it is held and the frame it comes up in: the first of those places the
    /// caret where it landed, or selects a word when it is a second press inside the double-click time, each
    /// after it drags the selection out to where the pointer is now, and the release ends the drag.
    /// </summary>
    protected internal override void TakeThePointer(WidgetTree tree, int widget, PointerFrame frame)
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
        else if (ASecondPressInTime(field, frame, tree.StyleOf(widget).Delay ?? NeutralLook.DoubleClickDelay))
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
            // A field the player has left is no longer being dragged in and no longer being composed into:
            // half of what an input method had in hand is not text anyone asked for, so it goes back out.
            field.StopSelecting();
            field.Editable.AbandonTheComposition();
        }

        return field.Stale(tree.ContentBoxOf(widget).Width);
    }

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<TextFieldWidget>(widget).MakeStale();

    // Which of the six caret steps an editing action makes, and whether it drags the selection along with
    // it, or nothing at all for an action that is not a move of the caret.
    private static (CaretStep Step, bool Extending)? WhereTheCaretGoes(EditAction action) => action switch
    {
        EditAction.ExtendLeft => (CaretStep.Left, true),
        EditAction.ExtendRight => (CaretStep.Right, true),
        EditAction.MoveWordLeft => (CaretStep.WordLeft, false),
        EditAction.MoveWordRight => (CaretStep.WordRight, false),
        EditAction.ExtendWordLeft => (CaretStep.WordLeft, true),
        EditAction.ExtendWordRight => (CaretStep.WordRight, true),
        EditAction.ExtendToTheFirst => (CaretStep.ToTheStart, true),
        EditAction.ExtendToTheLast => (CaretStep.ToTheEnd, true),
        _ => null,
    };

    // A key that moves the caret is also the end of any selection the pointer was still dragging out: the
    // player has gone back to the keyboard.
    private static bool TheCaretMoves(TextFieldWidget field, CaretStep step, bool extendingTheSelection)
    {
        field.StopSelecting();
        field.Editable.Move(step, extendingTheSelection);
        return true;
    }

    // Which face the field is painted in: a field that cannot be typed in is drawn as disabled whatever it
    // holds, and a field holding a number its range refuses is marked by a face of its own, so the player
    // sees which field he has to put right without a message anywhere near it.
    // The run's own area is what the clip is judged against, so it covers the whole text: a field scrolled on
    // by a few characters starts its run left of its box and must not be dropped for it.
    // The ink the characters the selection covers are drawn in, and nothing where the style keeps none for
    // picked text or the field has nothing selected: the text is then one run in the field's plain ink,
    // which is what every theme written before that field said.
    private static Rgba? PickedInkOf(TextFieldWidget field, in ResolvedStyle style) =>
        field.Editable.HasSelection ? style.SelectedForeground : null;

    // The characters the selection covers are drawn in the ink the style keeps for picked text, so they are
    // read against the accent the selection is filled with instead of all but disappearing into it. Every
    // run is placed from the start of the text, because a glyph's x is measured from there and not from the
    // run it ends up in.
    private static void WriteTheText(
        TextFieldWidget field, LaidOutRect box, in ResolvedStyle style, Rgba? picked, UiDrawList list)
    {
        var area = new LaidOutRect(
            box.X - field.Editable.ScrollInPixels, box.Y, field.TextWidth, box.Height);
        var plain = field.Enabled
            ? style.Foreground ?? NeutralLook.Text
            : style.DisabledForeground ?? NeutralLook.DisabledText;
        var glyphs = field.Glyphs;
        if (picked is not { } ink)
        {
            list.AddGlyphRun(area, field.PixelSize, plain, glyphs);
            return;
        }

        var text = field.Editable.Text;
        var from = TextLayout.GlyphsBefore(
            text[..field.Editable.SelectionFrom], field.Face, field.PixelSize);
        var to = TextLayout.GlyphsBefore(text[..field.Editable.SelectionTo], field.Face, field.PixelSize);
        WriteARunOf(list, area, field.PixelSize, plain, glyphs[..from]);
        WriteARunOf(list, area, field.PixelSize, ink, glyphs[from..to]);
        WriteARunOf(list, area, field.PixelSize, plain, glyphs[to..]);
    }

    // A run of no glyphs is no run: a selection at either end of the text would otherwise leave an empty
    // entry in the list for a renderer to walk over.
    private static void WriteARunOf(
        UiDrawList list, LaidOutRect area, int pixelSize, Rgba ink, ReadOnlySpan<LaidOutGlyph> glyphs)
    {
        if (glyphs.Length > 0)
        {
            list.AddGlyphRun(area, pixelSize, ink, glyphs);
        }
    }

    private static Rgba TheFaceOf(TextFieldWidget field, in ResolvedStyle style)
    {
        if (!field.Enabled)
        {
            return style.DisabledSurface ?? NeutralLook.DisabledSurface;
        }

        return field.Refused
            ? style.RefusedSurface ?? NeutralLook.RefusedSurface
            : style.Background ?? NeutralLook.Background;
    }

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
    private static bool ASecondPressInTime(TextFieldWidget field, PointerFrame frame, int inMilliseconds) =>
        field.PressedAtMilliseconds is { } pressed
        && frame.AtMilliseconds - pressed <= inMilliseconds;

    // The line under what an input method is still composing, along the bottom of the field's content box:
    // the composition is ordinary text in the buffer, so where it sits is read the same way a selection is.
    private static LaidOutRect TheCompositionIn(TextFieldWidget field, LaidOutRect box, int thickness)
    {
        var text = field.Editable.Text;
        var starts = field.Editable.ComposingFrom;
        var from = TextLayout.PenAfter(text[..starts], field.Face, field.PixelSize);
        var to = TextLayout.PenAfter(
            text[..(starts + field.Editable.Composition.Length)], field.Face, field.PixelSize);
        var under = Math.Max(0, box.Height - thickness);
        return new LaidOutRect(
            box.X + from - field.Editable.ScrollInPixels, box.Y + under, to - from, thickness);
    }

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
    private static void ThrowIfThereIsNoRoom(UiDrawList list, int quads, Rgba? picked, int glyphs)
    {
        var runs = glyphs > 0 ? (picked is null ? 1 : 3) : 0;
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
