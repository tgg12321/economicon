// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The <c>engine:tooltip</c> kind: a note drawn over everything else in the frame once the pointer has rested
/// on the widget the tooltip belongs to for the delay its style sets, in the colours that style gives it. It
/// takes no pointer of its own, so it never stands between the pointer and whatever it is over.
/// </summary>
internal sealed class TooltipType() : WidgetType(WidgetTree.Tooltip)
{
    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var tooltip = tree.StateOf<TooltipWidget>(widget);
        tooltip.LayOut(tree.RectangleOf(WidgetTree.Root), tooltip.OwnerBoxIn(tree));
        return 1;
    }

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        var tooltip = tree.StateOf<TooltipWidget>(widget);
        ref readonly var style = ref tree.StyleOf(widget);
        if (!tooltip.IsOpen(tree, style.Delay ?? NeutralLook.TooltipDelay))
        {
            return;
        }

        var glyphs = tooltip.Text.LaidOut.GlyphCount;
        if (list.RoomForQuads < 1)
        {
            throw new ArgumentException(
                "The draw list has room for no more quads, and this tooltip needs one.", nameof(list));
        }

        if (glyphs > 0)
        {
            TextType.ThrowIfThereIsNoRoom(list, glyphs);
        }

        list.AddQuad(tooltip.Box, style.Background ?? NeutralLook.TooltipBackground);
        if (glyphs > 0)
        {
            list.AddGlyphRun(
                tooltip.TextBox(),
                tooltip.Text.PixelSize,
                style.Foreground ?? NeutralLook.Text,
                tooltip.Text.Glyphs);
        }
    }

    protected internal override ReadOnlySpan<char> TextOf(WidgetTree tree, int widget) =>
        tree.StateOf<TooltipWidget>(widget).Text.Text;

    // A tooltip is a note about another widget: the pointer belongs to that widget, not to the note over it.
    protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;

    protected internal override bool DrawnOverEverything => true;

    protected internal override bool StartLayout(WidgetTree tree, int widget) =>
        tree.StateOf<TooltipWidget>(widget).MustLayOutAgain(tree);

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<TooltipWidget>(widget).Text.MakeStale();
}
