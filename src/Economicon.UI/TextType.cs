// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:text</c> kind: a run of text wrapped inside the box the tree gave the widget, in the
/// colour and at the size the style of its kind and class sets, and in the engine's neutral ink and its own
/// size where the theme sets neither.
/// </summary>
internal sealed class TextType() : WidgetType(WidgetTree.Text)
{
    // The field a fault about the run of text points at, as a layout file writes it.
    private const string TextField = "text";

    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var text = tree.StateOf<TextWidget>(widget);
        text.DrawAt(tree.StyleOf(widget).FontSize);
        text.LayOut(tree.ContentBoxOf(widget).Width);
        return 1;
    }

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        var text = tree.StateOf<TextWidget>(widget);
        if (text.LaidOut.GlyphCount == 0)
        {
            return;
        }

        ThrowIfThereIsNoRoom(list, text.LaidOut.GlyphCount);
        list.AddGlyphRun(
            tree.ContentBoxOf(widget),
            text.PixelSize,
            tree.StyleOf(widget).Foreground ?? NeutralLook.Text,
            text.Glyphs);
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;

    protected internal override void ReportWhatItCannotUse(WrittenWidget written)
    {
        if (written.Written is { Text: null, Binding: null })
        {
            written.Report(
                TextField,
                ContentErrorKind.MissingField,
                "A text widget says a run of text, so it is written with one or bound to a view model's "
                    + "text property.");
        }
    }

    protected internal override object? StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);

        // A bound run of text starts empty and the binding writes what the view model holds into it as the
        // screen is built, so nothing of the file has to repeat a value the view model already has.
        return new TextWidget(written.Text ?? "", face, pixelSize);
    }

    protected internal override BoundKind? ShowsBoundValue => BoundKind.Text;

    protected internal override void Bind(WidgetTree tree, int widget, WidgetBinding binding)
    {
        ArgumentNullException.ThrowIfNull(tree);
        binding.Shows(tree.StateOf<TextWidget>(widget));
    }

    protected internal override bool StartLayout(WidgetTree tree, int widget) =>
        tree.StateOf<TextWidget>(widget).Stale;

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<TextWidget>(widget).MakeStale();

    // The run is written only once there is room for all of it, so a list too small leaves no half-written frame.
    internal static void ThrowIfThereIsNoRoom(UiDrawList list, int glyphs)
    {
        if (list.RoomForGlyphRuns >= 1 && list.RoomForGlyphs >= glyphs)
        {
            return;
        }

        throw new ArgumentException(
            string.Format(
                CultureInfo.InvariantCulture,
                "The draw list has room for {0} more glyph runs and {1} more glyphs, and this text needs "
                    + "1 and {2}.",
                list.RoomForGlyphRuns,
                list.RoomForGlyphs,
                glyphs),
            nameof(list));
    }
}
