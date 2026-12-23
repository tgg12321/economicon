// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What a scroll container does to the widgets inside it: how far their content has been moved up, and the
/// area they are left to draw in.
/// </summary>
public sealed partial class WidgetTree
{
    /// <summary>
    /// How far the content of a scroll container has been moved up, in logical units, as it stood after the
    /// last layout brought it inside the content. Nothing else reads it: a scroll offset is presentation
    /// state, never saved and never hashed.
    /// </summary>
    public int ScrollOffsetOf(int widget)
    {
        ThrowIfNotAScrollContainer(widget);
        return _widgets[widget].ScrollOffset;
    }

    /// <summary>
    /// Scrolls a container's content to an offset, which the next layout brings inside the content: an offset
    /// above the first child or past the last one stops at that end.
    /// </summary>
    public void ScrollTo(int widget, int offset)
    {
        ThrowIfNotAScrollContainer(widget);
        _widgets[widget].ScrollOffset = offset;
        ReportChanged(widget);
    }

    /// <summary>
    /// Scrolls a container by what a mouse wheel turned, in notches, each notch worth
    /// <paramref name="stepInLogicalUnits"/>. A wheel turned away from the player reports notches above zero
    /// and moves the content back towards its top, as every desktop does. The step comes from the caller
    /// until themes supply one.
    /// </summary>
    public void ScrollByWheel(int widget, int notches, int stepInLogicalUnits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stepInLogicalUnits);
        ScrollTo(widget, ScrollOffsetOf(widget) - (notches * stepInLogicalUnits));
    }

    /// <summary>
    /// The area a widget is drawn inside: the screen, cut down by the content box of every scroll container
    /// above it. Whatever draws the widget clips to this, and anything of it outside is not drawn and not hit.
    /// </summary>
    public LaidOutRect ClipOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        var clip = _widgets[Root].Rectangle;
        for (var above = _widgets[widget].Parent; above != NoParent; above = _widgets[above].Parent)
        {
            if (_widgets[above].Kind == ScrollKind)
            {
                clip = clip.IntersectedWith(ContentBoxOf(above));
            }
        }

        return clip;
    }

    private void ThrowIfNotAScrollContainer(int widget)
    {
        ThrowIfNotAWidget(widget);
        if (_widgets[widget].Kind != ScrollKind)
        {
            throw new ArgumentException(
                $"Widget {widget} is of kind {_types.IdOfKind(_widgets[widget].Kind)}, which does not scroll. "
                + $"Only {Scroll} does.",
                nameof(widget));
        }
    }
}
