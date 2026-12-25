// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

// Writing a screen into a frame of a draw list: every widget whose kind draws, each under the clip of the
// scroll containers above it, and then whatever a kind draws over the whole frame.
public sealed partial class WidgetTree
{
    /// <summary>The quads the focus mark is written as: one along each edge of the focused widget.</summary>
    private const int EdgesOfTheFocusMark = 4;

    /// <summary>
    /// How many rows the last draw list written from this screen holds, added up over every widget whose
    /// content is rows: the rows the last layout laid out and no others, however many the sources hold. A
    /// screen that stood still lays no row out again (<see cref="RowsLaidOut"/>) and still draws these.
    /// </summary>
    public int RowsDrawn { get; private set; }

    /// <summary>
    /// Writes this screen into a frame of a draw list: every widget whose kind draws, in the order the
    /// widgets were added, each under the clip of the scroll containers above it, so a child is drawn over
    /// its parent. Every colour and size comes from the style the theme in use resolved for each widget's
    /// kind and class; no kind holds one, and nothing is passed in per frame.
    /// </summary>
    public void WriteDrawList(UiDrawList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        ThrowIfWaitingToBeBound();
        RowsDrawn = 0;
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
                type.WriteDrawList(this, widget, list);
                RowsDrawn += type.RowsOf(this, widget).LaidOut;
            }

            waiting = WithTheChildrenOf(widget, waiting, ClipForTheChildrenOf(widget, clip));
        }

        WriteTheFocusMark(list);
        WriteWhatIsDrawnOverEverything(list);
    }

    /// <summary>
    /// Marks the widget holding the keyboard, after every widget has been written and before whatever is
    /// drawn over the whole frame: a focused container is marked over the children drawn inside it, and a
    /// note opening over the screen still covers the mark. The mark is under the focused widget's own clip,
    /// so a focus a scroll container has taken out of sight shows nothing. Its colour and its thickness are
    /// the theme's, under <see cref="FocusMark"/>; a theme that gives it no thickness draws no mark.
    /// </summary>
    private void WriteTheFocusMark(UiDrawList list)
    {
        var focused = Focused;
        ref readonly var style = ref _theme.Style(_focusMarkStyle);
        var asked = style.Thickness ?? NeutralLook.FocusMarkThickness;
        if (focused == NoWidget || asked <= 0)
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
        var mark = style.Accent ?? NeutralLook.FocusMark;
        var box = _widgets[focused].Rectangle;
        var thickness = Math.Min(asked, box.Height);
        var sides = box.Height - (2 * thickness);
        list.AddQuad(new LaidOutRect(box.X, box.Y, box.Width, thickness), mark);
        list.AddQuad(
            new LaidOutRect(box.X, box.Y + box.Height - thickness, box.Width, thickness), mark);
        list.AddQuad(new LaidOutRect(box.X, box.Y + thickness, thickness, sides), mark);
        list.AddQuad(
            new LaidOutRect(box.X + box.Width - thickness, box.Y + thickness, thickness, sides), mark);
    }

    // A tooltip, and anything else a kind draws over the whole frame, goes in after every other widget, in
    // the order the widgets were added and under the frame's own area: it is not cut off by the clip of a
    // scroll container above it, and nothing written later is drawn over it.
    private void WriteWhatIsDrawnOverEverything(UiDrawList list)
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
                type.WriteDrawList(this, widget, list);
                RowsDrawn += type.RowsOf(this, widget).LaidOut;
            }
        }
    }
}
