// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

public sealed partial class WidgetTree
{
    /// <summary>What is under a point no widget covers.</summary>
    public const int NoWidget = -1;

    /// <summary>
    /// How many points this screen has been tested at since the last pointer report started, which is the
    /// frame's own count: a frame in which the pointer moved costs one, and one in which the wheel turned
    /// costs the wheel's walk another. A screen reports this to show what the pointer costs per frame.
    /// </summary>
    public int HitTests { get; private set; }

    /// <summary>
    /// The topmost widget under a point in pixels: the last widget in the order the tree is drawn in whose
    /// own box holds the point and whose clip still shows that part of it. Hit testing walks the tree the
    /// way drawing does, so the two agree about every pixel. Content that overflows a container which does
    /// not scroll is found wherever it is drawn, content a scroll container has clipped away is not found at
    /// all, and a point a container holds but none of its children do is the container's own: a point in its
    /// padding hits the container.
    /// </summary>
    public int WidgetUnder(int xInPixels, int yInPixels)
    {
        ThrowIfThereAreNoPixelsYet();
        return Under(xInPixels, yInPixels, onlyThoseBlockingThePointer: false);
    }

    /// <summary>
    /// The topmost widget under a point that keeps the pointer from what is behind it, so that the press and
    /// hover a pointer report leaves behind land on a button rather than on the container drawn under it, and
    /// on a disabled button rather than on whatever that covers.
    /// </summary>
    private int WidgetBlockingThePointerUnder(int xInPixels, int yInPixels) =>
        Under(xInPixels, yInPixels, onlyThoseBlockingThePointer: true);

    /// <summary>Starts a frame's count of hit tests, which the pointer report that opens the frame does.</summary>
    private void StartCountingHitTests() => HitTests = 0;

    private int Under(int xInPixels, int yInPixels, bool onlyThoseBlockingThePointer)
    {
        HitTests++;
        var under = NoWidget;
        var waiting = 0;
        _descent[waiting] = Root;
        _descentClips[waiting++] = _scale.PixelsOf(_widgets[Root].Rectangle);
        while (waiting > 0)
        {
            waiting--;
            var widget = _descent[waiting];
            var clip = _descentClips[waiting];
            if (!clip.Contains(xInPixels, yInPixels))
            {
                // Nothing in this subtree is drawn at the point, so nothing in it can be hit either.
                continue;
            }

            if (_scale.PixelsOf(_widgets[widget].Rectangle).Contains(xInPixels, yInPixels)
                && (!onlyThoseBlockingThePointer || BlocksPointer(widget)))
            {
                // A widget drawn later covers one drawn earlier, so the last match is the topmost.
                under = widget;
            }

            waiting = WithTheChildrenOf(widget, waiting, PixelClipForTheChildrenOf(widget, clip));
        }

        return under;
    }

    // The clip comes down the tree in pixels so that only a widget's own box is turned into pixels per
    // widget, which halves what a hit test over a screen of a thousand widgets costs. Cutting a clip down in
    // pixels gives the pixels of the cut: an intersection takes the furthest of two edges, and rounding an
    // edge never reorders two of them.
    private LaidOutRect PixelClipForTheChildrenOf(int widget, LaidOutRect clipInPixels) =>
        _widgets[widget].Kind == ScrollKind
            ? clipInPixels.IntersectedWith(_scale.PixelsOf(ContentBoxOf(widget)))
            : clipInPixels;
}
