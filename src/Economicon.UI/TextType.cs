// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>The <c>engine:text</c> kind: a run of text wrapped inside the box the tree gave the widget.</summary>
internal sealed class TextType() : WidgetType(WidgetTree.Text)
{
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

    protected internal override ReadOnlySpan<char> TextOf(WidgetTree tree, int widget) =>
        tree.StateOf<TextWidget>(widget).Text;

    /// <summary>
    /// Reports the property the text shows when a view model bound one, and nothing at all otherwise: a
    /// label's run of text is already what the widget says.
    /// </summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        if (tree.StateOf<TextWidget>(widget).BoundTo is { } property)
        {
            state.Write("bound", property);
        }
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;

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
