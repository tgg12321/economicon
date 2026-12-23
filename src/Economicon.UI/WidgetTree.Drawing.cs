// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

// Writing a screen into a frame of a draw list: every widget whose kind draws, each under the clip of the
// scroll containers above it, and then whatever a kind draws over the whole frame.
public sealed partial class WidgetTree
{
    /// <summary>
    /// Writes this screen into a frame of a draw list: every widget whose kind draws, in the order the
    /// widgets were added, each under the clip of the scroll containers above it, so a child is drawn over
    /// its parent. Every colour and size comes from the style the theme in use resolved for each widget's
    /// kind and class; no kind holds one, and nothing is passed in per frame.
    /// </summary>
    public void WriteDrawList(UiDrawList list)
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
                type.WriteDrawList(this, widget, list);
            }

            waiting = WithTheChildrenOf(widget, waiting, ClipForTheChildrenOf(widget, clip));
        }

        WriteWhatIsDrawnOverEverything(list);
    }

    // A tooltip, and anything else a kind draws over the whole frame, goes in after every other widget, in
    // the order the widgets were added and under the frame's own area: it is not cut off by the clip of a
    // scroll container above it, and nothing written later is drawn over it.
    private void WriteWhatIsDrawnOverEverything(UiDrawList list)
    {
        for (var drawn = 0; drawn < _drawnCount; drawn++)
        {
            var widget = _drawn[drawn];
            var type = _types.TypeOf(_widgets[widget].Kind)!;
            if (type.DrawnOverEverything)
            {
                list.ClipTo(_widgets[Root].Rectangle);
                type.WriteDrawList(this, widget, list);
            }
        }
    }
}
