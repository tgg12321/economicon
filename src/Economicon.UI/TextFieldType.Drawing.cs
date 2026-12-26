// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Render;

namespace Economicon.UI;

/// <content>
/// What a field puts in a draw list: its face, the text inside it with whatever the selection covers in an
/// ink of its own, the line under what an input method is still composing, and the caret. Every colour and
/// thickness of it is the resolved style of the field's kind, falling back on the engine's neutral look.
/// </content>
internal sealed partial class TextFieldType
{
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

    // The ink the characters the selection covers are drawn in, and nothing where the style keeps none for
    // picked text or the field has nothing selected: the text is then one run in the field's plain ink,
    // which is what every theme written before that field said.
    private static Rgba? PickedInkOf(TextFieldWidget field, in ResolvedStyle style) =>
        field.Editable.HasSelection ? style.SelectedForeground : null;

    // The run's own area is what the clip is judged against, so it covers the whole text: a field scrolled on
    // by a few characters starts its run left of its box and must not be dropped for it.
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

    // Which face the field is painted in: a field that cannot be typed in is drawn as disabled whatever it
    // holds, and a field holding a number its range refuses is marked by a face of its own, so the player
    // sees which field he has to put right without a message anywhere near it.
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
