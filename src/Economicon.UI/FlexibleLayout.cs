// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Sizes and places the children of one container: each child starts at the size it asks for, the space left
/// over goes to the children that grow and the space the container is short of comes back from the children
/// that shrink, every size is held inside the child's own minimum and maximum, and what is still over is
/// placed by the container's alignment. All of it in whole logical units, so a layout is the same everywhere.
/// </summary>
internal sealed class FlexibleLayout
{
    // One container's children at a time: a container is sized and placed before the walk descends into any
    // of them, so these two are reused all the way down and nothing is allocated once they are big enough.
    private int[] _sized = new int[8];
    private bool[] _settled = new bool[8];

    /// <summary>
    /// Gives every child of <paramref name="holder"/> its rectangle inside <paramref name="inside"/>, the
    /// container's content box, moved back along the axis by <paramref name="scrollOffset"/> logical units.
    /// <paramref name="alongX"/> says the container's axis runs left to right. Answers the offset the content
    /// actually reached: an offset above the first child or past the last one stops at that end, so a
    /// container whose content no longer fills it comes back to its start. <paramref name="scrollLimit"/>
    /// comes back as the farthest this content can be scrolled, which is 0 when it fits.
    /// </summary>
    internal int Arrange(
        Widget[] widgets,
        Widget holder,
        LaidOutRect inside,
        bool alongX,
        int scrollOffset,
        out int scrollLimit)
    {
        if (_sized.Length < holder.ChildCount)
        {
            _sized = new int[holder.ChildCount];
            _settled = new bool[holder.ChildCount];
        }

        var asked = SizeAlongTheAxis(widgets, holder, inside, alongX);
        var leftOver = Share(widgets, holder, alongX, asked);

        // Whatever the children did not take is what the content runs short of the container, so what it runs
        // past the container is that shortfall the other way round, and that is as far as it can be scrolled.
        scrollLimit = Math.Max(0, -leftOver);
        var offset = Math.Clamp(scrollOffset, 0, scrollLimit);
        Place(widgets, holder, MovedBack(inside, alongX, offset), alongX, leftOver);
        return offset;
    }

    private static LaidOutRect MovedBack(LaidOutRect inside, bool alongX, int offset) =>
        alongX ? inside with { X = inside.X - offset } : inside with { Y = inside.Y - offset };

    /// <summary>
    /// Gives each child the size it asks for along the container's axis, clamped to its own minimum and
    /// maximum, and answers how much of the container's content box is left over once the gaps are counted.
    /// A negative answer means the children ask for more than the container has.
    /// </summary>
    private int SizeAlongTheAxis(Widget[] widgets, Widget holder, LaidOutRect inside, bool alongX)
    {
        var taken = 0;
        var shown = 0;
        for (var place = 0; place < holder.ChildCount; place++)
        {
            var child = holder.FirstChild + place;

            // A child its own reading hides takes no size and no gap, so the children under it close up over
            // it rather than leaving a hole where it was. Settled, so no round of the sharing below gives it
            // any of the space its siblings are placed in.
            if (widgets[child].HiddenByItsReading)
            {
                _sized[place] = 0;
                _settled[place] = true;
                continue;
            }

            var asked = widgets[child].Layout;
            ThrowIfAMinimumIsAboveItsMaximum(child, asked);
            _sized[place] = Clamped(alongX ? asked.Width : asked.Height, asked, alongX);
            _settled[place] = false;
            taken += _sized[place];
            shown++;
        }

        return (alongX ? inside.Width : inside.Height) - taken - (holder.Layout.Gap * AtLeastNoGaps(shown - 1));
    }

    private static int AtLeastNoGaps(int gaps) => gaps > 0 ? gaps : 0;

    /// <summary>
    /// Hands the space a container has left over to the children that grow, or takes the space it is short
    /// of back from the children that shrink, in proportion to their weights. A child that reaches its
    /// minimum or its maximum keeps that size and what it could not take or give goes round again among the
    /// others. Answers the space still unplaced, which is what the container's alignment then uses.
    /// </summary>
    private int Share(Widget[] widgets, Widget holder, bool alongX, int leftOver)
    {
        // Each round either hands out every remaining unit or settles at least one child at a bound, so the
        // loop runs at most once per child.
        while (leftOver != 0)
        {
            var weights = WeightsOfTheUnsettled(widgets, holder, leftOver > 0);
            if (weights == 0)
            {
                // Nothing left grows or shrinks, so this space stays over: the container's alignment places
                // it, or the children reach outside the container.
                return leftOver;
            }

            leftOver -= HandOutARound(widgets, holder, alongX, leftOver, weights);
        }

        return 0;
    }

    /// <summary>
    /// Gives each unsettled child its share of one round, clamped to its own minimum and maximum, and answers
    /// how much of <paramref name="leftOver"/> that placed. A child the clamp moved is settled: it keeps the
    /// size it reached and takes no part in later rounds.
    /// </summary>
    private int HandOutARound(Widget[] widgets, Widget holder, bool alongX, int leftOver, int weights)
    {
        var growing = leftOver > 0;
        var unit = growing ? 1 : -1;
        var oddUnits = UnitsTheDivisionDrops(widgets, holder, leftOver, weights) * unit;
        var handedOut = 0;
        var placed = 0;
        for (var place = 0; place < holder.ChildCount; place++)
        {
            var child = holder.FirstChild + place;
            var weight = _settled[place] ? 0 : WeightOf(widgets, child, growing);
            if (weight == 0)
            {
                continue;
            }

            var share = (leftOver * weight / weights) + (handedOut < oddUnits ? unit : 0);
            handedOut++;

            var wanted = _sized[place] + share;
            var settled = Clamped(wanted, widgets[child].Layout, alongX);
            _settled[place] = settled != wanted;
            placed += settled - _sized[place];
            _sized[place] = settled;
        }

        return placed;
    }

    private int WeightsOfTheUnsettled(Widget[] widgets, Widget holder, bool growing)
    {
        var weights = 0;
        for (var place = 0; place < holder.ChildCount; place++)
        {
            if (!_settled[place])
            {
                weights += WeightOf(widgets, holder.FirstChild + place, growing);
            }
        }

        return weights;
    }

    // Integer division drops a fraction of a unit per child, always towards zero. The units it drops are
    // handed out one each from the earliest growing or shrinking child onwards, so the whole space is placed.
    private int UnitsTheDivisionDrops(Widget[] widgets, Widget holder, int leftOver, int weights)
    {
        var dropped = leftOver;
        for (var place = 0; place < holder.ChildCount; place++)
        {
            if (!_settled[place])
            {
                dropped -= leftOver * WeightOf(widgets, holder.FirstChild + place, leftOver > 0) / weights;
            }
        }

        return dropped;
    }

    private void Place(Widget[] widgets, Widget holder, LaidOutRect inside, bool alongX, int leftOver)
    {
        var across = holder.Layout.CrossAlignment;
        var along = (alongX ? inside.X : inside.Y) + holder.Layout.MainAlignment switch
        {
            MainAlignment.Centre => HalfTowardsTheStart(leftOver),
            MainAlignment.End => leftOver,
            _ => 0,
        };
        var crossStart = alongX ? inside.Y : inside.X;
        var crossRoom = alongX ? inside.Height : inside.Width;

        for (var place = 0; place < holder.ChildCount; place++)
        {
            var child = holder.FirstChild + place;

            // A child the screen does not show is left with no box at all, so nothing reads the box it held
            // when it was last shown, and the children after it are placed as though it were not there.
            if (widgets[child].HiddenByItsReading)
            {
                widgets[child].Rectangle = default;
                continue;
            }

            var asked = widgets[child].Layout;
            var stated = alongX ? asked.Height : asked.Width;
            var crossSize = Clamped(
                stated > 0 ? stated : across == CrossAlignment.Stretch ? crossRoom : 0, asked, !alongX);
            var crossAt = crossStart + across switch
            {
                CrossAlignment.Centre => HalfTowardsTheStart(crossRoom - crossSize),
                CrossAlignment.End => crossRoom - crossSize,
                _ => 0,
            };

            var box = alongX
                ? new LaidOutRect(along, crossAt, _sized[place], crossSize)
                : new LaidOutRect(crossAt, along, crossSize, _sized[place]);
            if (widgets[child].Rectangle != box)
            {
                widgets[child].Rectangle = box;

                // A child this placing moved or resized has to place its own children again. The mark is
                // only ever set here, never cleared: the child may carry a change of its own already.
                widgets[child].Changed = true;
            }

            along += _sized[place] + holder.Layout.Gap;
        }
    }

    private static int WeightOf(Widget[] widgets, int child, bool growing)
    {
        var asked = widgets[child].Layout;
        return growing ? asked.Grow : asked.Shrink;
    }

    private static int Clamped(int size, WidgetLayout asked, bool alongX)
    {
        var smallest = alongX ? asked.MinimumWidth : asked.MinimumHeight;
        var largest = alongX ? asked.MaximumWidth : asked.MaximumHeight;
        if (size < smallest)
        {
            return smallest;
        }

        return largest > 0 && size > largest ? largest : size;
    }

    // Rounded towards the start, so a half unit lands on the start side whichever way the content goes: a
    // plain division by two would round the other way for a container its children overflow.
    private static int HalfTowardsTheStart(int space) => space >= 0 ? space / 2 : (space - 1) / 2;

    private static void ThrowIfAMinimumIsAboveItsMaximum(int widget, WidgetLayout asked)
    {
        if (asked.MaximumWidth > 0 && asked.MinimumWidth > asked.MaximumWidth)
        {
            throw new InvalidOperationException(
                $"Widget {widget} asks for a minimum width of {asked.MinimumWidth} and a maximum width of "
                + $"{asked.MaximumWidth}, so no width would do.");
        }

        if (asked.MaximumHeight > 0 && asked.MinimumHeight > asked.MaximumHeight)
        {
            throw new InvalidOperationException(
                $"Widget {widget} asks for a minimum height of {asked.MinimumHeight} and a maximum height of "
                + $"{asked.MaximumHeight}, so no height would do.");
        }
    }
}
