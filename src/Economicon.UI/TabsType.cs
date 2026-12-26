// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:tabs</c> kind: a strip of headers along the top of the widget, in the colours of the style
/// of its kind and class with the chosen header in that style's accent, and the chosen tab's own child widget
/// filling what the strip leaves. A click on a header chooses that tab.
/// </summary>
internal sealed class TabsType() : WidgetType(WidgetTree.Tabs)
{
    // The fields a fault about the strip points at, as a layout file writes them.
    private const string HeadersField = "headers";

    private const string HeaderHeightField = "headerHeight";

    private const string HeaderPaddingField = "headerPadding";

    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var tabs = tree.StateOf<TabsWidget>(widget);
        ThrowIfTheTabsHaveNoContent(tree, widget, tabs);
        tabs.LayOut(StripOf(tree, widget, tabs), tree.Face);

        // Every header's label is laid out again, so the runs rebuilt are the tabs there are.
        return tabs.TabCount;
    }

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        var tabs = tree.StateOf<TabsWidget>(widget);
        ThrowIfThereIsNoRoom(list, tabs);

        ref readonly var style = ref tree.StyleOf(widget);
        var chosen = style.Accent ?? NeutralLook.ChosenHeader;
        var header = style.Surface ?? NeutralLook.Header;
        var ink = style.Foreground ?? NeutralLook.Text;
        list.AddQuad(tabs.HeaderStrip, style.Background ?? NeutralLook.Background);
        for (var tab = 0; tab < tabs.TabCount; tab++)
        {
            list.AddQuad(tabs.HeaderOf(tab), tab == tabs.Chosen ? chosen : header);
        }

        for (var tab = 0; tab < tabs.TabCount; tab++)
        {
            var glyphs = tabs.GlyphsOf(tab);
            if (glyphs.Length > 0)
            {
                list.AddGlyphRun(tabs.LabelBoxOf(tab), tabs.PixelSize, ink, glyphs);
            }
        }
    }

    protected internal override WidgetFields FieldsItReads =>
        WidgetFields.Headers | WidgetFields.HeaderHeight | WidgetFields.HeaderPadding;

    // A click on the header strip chooses a tab, so the tabs widget answers the pointer rather than letting
    // the click fall through. The chosen tab's own content is drawn over it and is found first where the two
    // overlap, so a button inside a tab still takes its own clicks.
    protected internal override void ReportWhatItCannotUse(WrittenWidget written)
    {
        var strip = written.Written;
        if (strip.Headers is not { Count: > 0 })
        {
            written.Report(
                HeadersField,
                ContentErrorKind.MissingField,
                "A tabs widget shows one tab under each of its headers, so it is written with at least one "
                    + "header and holds one widget per header.");
        }

        written.ReportASizeItCannotUse(
            HeaderHeightField,
            strip.HeaderHeight,
            1,
            "A tabs widget's headers stand in a strip along its top, so it is written with how high that "
                + "strip is.");
        written.ReportASizeItCannotUse(
            HeaderPaddingField,
            strip.HeaderPadding,
            0,
            "A tabs widget keeps each header's label this far from the sides of its own header.");
    }

    protected internal override bool StateReadsTheViewModel => false;

    protected internal override object StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        return new TabsWidget(
            [.. written.Headers!],
            (int)written.HeaderHeight!.Pixels,
            (int)(written.HeaderPadding?.Pixels ?? 0),
            face,
            pixelSize);
    }

    /// <summary>Reports which tab is chosen and how many there are to choose from.</summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        var tabs = tree.StateOf<TabsWidget>(widget);
        state.Write("chosen", tabs.Chosen);
        state.Write("tabCount", tabs.TabCount);
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) => true;

    // One stop for the strip of headers; what the chosen tab holds is reached by going on along the order.
    protected internal override bool TakesFocus(WidgetTree tree, int widget) => true;

    protected internal override void Clicked(WidgetTree tree, int widget, PointerFrame frame) =>
        tree.StateOf<TabsWidget>(widget).ChooseTheHeaderAt(tree, frame.XInPixels, frame.YInPixels);

    // A tab is chosen by pressing its header, which is the same input a table's column header takes
    // (WidgetTree.SortBy): a press by index lands on the middle of the header and the widget's own Clicked
    // above answers it. Without these two a screen's tabs could be reached only by a pointer at coordinates,
    // which an agent driving a screen it cannot see has none of (work/m5-sample-screen/progress.md, T2).
    protected internal override int SortableColumns(WidgetTree tree, int widget) =>
        tree.StateOf<TabsWidget>(widget).TabCount;

    protected internal override LaidOutRect HeaderOfColumn(WidgetTree tree, int widget, int column) =>
        tree.StateOf<TabsWidget>(widget).HeaderOf(column);

    protected internal override bool Navigate(WidgetTree tree, int widget, NavigationAction action) =>
        tree.StateOf<TabsWidget>(widget).Navigate(action);

    protected internal override int ChildShown(WidgetTree tree, int widget, out LaidOutRect box)
    {
        var tabs = tree.StateOf<TabsWidget>(widget);
        var content = tree.ContentBoxOf(widget);
        var strip = StripOf(tree, widget, tabs).Height;
        box = new LaidOutRect(content.X, content.Y + strip, content.Width, content.Height - strip);
        return tabs.Chosen;
    }

    protected internal override bool StartLayout(WidgetTree tree, int widget) =>
        tree.StateOf<TabsWidget>(widget).MustLayOutAgain();

    protected internal override void WriteShownText(WidgetTree tree, int widget, ShownText into) =>
        tree.StateOf<TabsWidget>(widget).WriteShownText(into);

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<TabsWidget>(widget).MakeEverythingStale();

    // The strip takes the top of the content box, and all of it where the widget is shorter than the strip:
    // a tabs widget squeezed to nothing shows its headers cut off rather than a tab laid out above them.
    private static LaidOutRect StripOf(WidgetTree tree, int widget, TabsWidget tabs)
    {
        var content = tree.ContentBoxOf(widget);
        return content with { Height = Math.Min(tabs.HeaderHeight, content.Height) };
    }

    private static void ThrowIfTheTabsHaveNoContent(WidgetTree tree, int widget, TabsWidget tabs)
    {
        if (tree.ChildCountOf(widget) == tabs.TabCount)
        {
            return;
        }

        throw new InvalidOperationException(
            string.Format(
                CultureInfo.InvariantCulture,
                "Widget {0} shows {1} tabs and holds {2} children. A tabs widget holds the content of each "
                    + "of its tabs as one child, in header order.",
                widget,
                tabs.TabCount,
                tree.ChildCountOf(widget)));
    }

    // Room for the whole widget is checked before anything is written, so a frame too small for it leaves no
    // half-written strip behind.
    private static void ThrowIfThereIsNoRoom(UiDrawList list, TabsWidget tabs)
    {
        var quads = 1 + tabs.TabCount;
        var glyphs = tabs.GlyphCount();
        if (list.RoomForQuads >= quads
            && list.RoomForGlyphRuns >= tabs.TabCount
            && list.RoomForGlyphs >= glyphs)
        {
            return;
        }

        throw new ArgumentException(
            string.Format(
                CultureInfo.InvariantCulture,
                "The draw list has room for {0} more quads, {1} more glyph runs and {2} more glyphs, and "
                    + "these tabs need {3}, {4} and {5}.",
                list.RoomForQuads,
                list.RoomForGlyphRuns,
                list.RoomForGlyphs,
                quads,
                tabs.TabCount,
                glyphs),
            nameof(list));
    }
}
