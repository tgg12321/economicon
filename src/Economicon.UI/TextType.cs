// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;

namespace Economicon.UI;

/// <summary>The <c>engine:text</c> kind: a run of text wrapped inside the box the tree gave the widget.</summary>
internal sealed class TextType() : WidgetType(WidgetTree.Text)
{
    // The field a fault about the run of text points at, as a layout file writes it.
    private const string TextField = "text";

    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        tree.StateOf<TextWidget>(widget).LayOut(tree.ContentBoxOf(widget).Width);
        return 1;
    }

    protected internal override void WriteDrawList(
        WidgetTree tree, int widget, UiDrawList list, WidgetLooks looks)
    {
        var text = tree.StateOf<TextWidget>(widget);
        if (text.LaidOut.GlyphCount == 0)
        {
            return;
        }

        ThrowIfThereIsNoRoom(list, text.LaidOut.GlyphCount);
        list.AddGlyphRun(tree.ContentBoxOf(widget), text.PixelSize, looks.Text, text.Glyphs);
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;

    protected internal override void ReportWhatItCannotUse(WrittenWidget written)
    {
        if (written.Written.Text is null)
        {
            written.Report(
                TextField,
                ContentErrorKind.MissingField,
                "A text widget says a run of text, so it is written with one.");
        }
    }

    protected internal override object? StateFrom(WidgetDef written, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        return new TextWidget(written.Text!, face, pixelSize);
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
