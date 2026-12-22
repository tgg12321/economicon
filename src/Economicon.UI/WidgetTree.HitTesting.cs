// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

public sealed partial class WidgetTree
{
    /// <summary>What is under a point no widget covers.</summary>
    public const int NoWidget = -1;

    /// <summary>
    /// The topmost widget under a point in pixels, which is the deepest widget whose own box holds the point
    /// and that no scroll container above it clips away. Children are searched last first, the order they
    /// are drawn in, so a widget drawn over another is the one found. A point a container holds but none of
    /// its children do is the container's own: a point in its padding hits the container.
    /// </summary>
    public int WidgetUnder(int xInPixels, int yInPixels)
    {
        ThrowIfThereAreNoPixelsYet();
        var clip = _scale.PixelsOf(_widgets[Root].Rectangle);
        if (!clip.Contains(xInPixels, yInPixels))
        {
            return NoWidget;
        }

        var under = Root;
        while (true)
        {
            var holder = _widgets[under];
            if (holder.Kind == ScrollKind)
            {
                clip = clip.IntersectedWith(_scale.PixelsOf(ContentBoxOf(under)));
                if (!clip.Contains(xInPixels, yInPixels))
                {
                    // The point is on the container itself: its padding, or content it has scrolled away.
                    return under;
                }
            }

            var deeper = DeepestChildUnder(holder, xInPixels, yInPixels);
            if (deeper == NoWidget)
            {
                return under;
            }

            under = deeper;
        }
    }

    private int DeepestChildUnder(Widget holder, int xInPixels, int yInPixels)
    {
        for (var child = holder.FirstChild + holder.ChildCount - 1; child >= holder.FirstChild; child--)
        {
            if (_scale.PixelsOf(_widgets[child].Rectangle).Contains(xInPixels, yInPixels))
            {
                return child;
            }
        }

        return NoWidget;
    }
}
