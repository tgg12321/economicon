// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

// Writing a screen into a frame of a draw list: every widget whose kind draws, each under the clip of the
// scroll containers above it, and then whatever a kind draws over the whole frame.
public sealed partial class WidgetTree
{
    /// <summary>The quads the focus mark is written as: one along each edge of the focused widget.</summary>
    private const int EdgesOfTheFocusMark = 4;

    /// <summary>
    /// Writes this screen into a frame of a draw list: every widget whose kind draws, in the order the
    /// widgets were added, each under the clip of the scroll containers above it, so a child is drawn over
    /// its parent. <paramref name="looks"/> is where every colour and size comes from; no kind holds one.
    /// </summary>
    public void WriteDrawList(UiDrawList list, WidgetLooks looks)
    {
        ArgumentNullException.ThrowIfNull(list);
        var waiting = 0;
        _descent[waiting] = Root;
        _descentClips[waiting++] = _widgets[Root].Rectangle;
        while (waiting > 0)
        {
            waiting--;
            var widget = _descent[waiting];
            var clip = _descentClips[waiting];
            var type = _types.TypeOf(_widgets[widget].Kind);
            if (type is not null && !type.DrawnOverEverything)
            {
                list.ClipTo(clip);
                type.WriteDrawList(this, widget, list, looks);
            }

            waiting = WithTheChildrenOf(widget, waiting, ClipForTheChildrenOf(widget, clip));
        }

        WriteTheFocusMark(list, looks);
        WriteWhatIsDrawnOverEverything(list, looks);
    }

    /// <summary>
    /// Marks the widget holding the keyboard, after every widget has been written and before whatever is
    /// drawn over the whole frame: a focused container is marked over the children drawn inside it, and a
    /// note opening over the screen still covers the mark. The mark is under the focused widget's own clip,
    /// so a focus a scroll container has taken out of sight shows nothing.
    /// </summary>
    private void WriteTheFocusMark(UiDrawList list, WidgetLooks looks)
    {
        var focused = Focused;
        if (focused == NoWidget || looks.FocusMarkThickness <= 0)
        {
            return;
        }

        if (list.RoomForQuads < EdgesOfTheFocusMark)
        {
            throw new InvalidOperationException(
                $"The focus mark round widget {focused} needs {EdgesOfTheFocusMark} quads and the frame has "
                + $"room for {list.RoomForQuads}.");
        }

        list.ClipTo(ClipOf(focused));
        var box = _widgets[focused].Rectangle;
        var thickness = Math.Min(looks.FocusMarkThickness, box.Height);
        var sides = box.Height - (2 * thickness);
        list.AddQuad(new LaidOutRect(box.X, box.Y, box.Width, thickness), looks.FocusMark);
        list.AddQuad(
            new LaidOutRect(box.X, box.Y + box.Height - thickness, box.Width, thickness), looks.FocusMark);
        list.AddQuad(new LaidOutRect(box.X, box.Y + thickness, thickness, sides), looks.FocusMark);
        list.AddQuad(
            new LaidOutRect(box.X + box.Width - thickness, box.Y + thickness, thickness, sides),
            looks.FocusMark);
    }

    // A tooltip, and anything else a kind draws over the whole frame, goes in after every other widget, in
    // the order the widgets were added and under the frame's own area: it is not cut off by the clip of a
    // scroll container above it, and nothing written later is drawn over it.
    private void WriteWhatIsDrawnOverEverything(UiDrawList list, WidgetLooks looks)
    {
        // Its own layer, so the renderer draws it over every quad, line and glyph run the screen wrote and
        // not only over the quads the drawer happened to walk before it.
        list.DrawOverTheWholeFrame();
        for (var drawn = 0; drawn < _drawnCount; drawn++)
        {
            var widget = _drawn[drawn];
            var type = _types.TypeOf(_widgets[widget].Kind)!;
            if (type.DrawnOverEverything)
            {
                list.ClipTo(_widgets[Root].Rectangle);
                type.WriteDrawList(this, widget, list, looks);
            }
        }
    }
}
