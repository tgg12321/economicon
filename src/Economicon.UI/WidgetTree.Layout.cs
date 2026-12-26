// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

// Laying a screen out, and what a layout keeps from the last one: every widget carries the mark of whether it
// must be laid out again, so a descent walks only into the subtrees something moved in.
public sealed partial class WidgetTree
{
    /// <summary>
    /// How many widgets the last layout laid out again. A layout of a tree nothing changed in answers zero;
    /// a scene or the CLI reports this to show that only what changed was worked on.
    /// </summary>
    public int WidgetsLaidOutAgain { get; private set; }

    /// <summary>
    /// How many glyph runs the last layout laid out again, added up over every widget it reached: a layout
    /// of a screen nothing changed in answers zero, and so does a frame in which the pointer alone moved,
    /// because nothing the pointer does lays anything out. A screen reports this to show what a frame's text
    /// cost.
    /// </summary>
    public int GlyphRunsRebuilt { get; private set; }

    /// <summary>
    /// How many rows the last layout laid out again, added up over every widget whose content is rows that
    /// it reached: a table of ten thousand rows counts the few dozen its area shows, and a screen nothing
    /// changed in counts none. A screen reports this beside <see cref="RowsDrawn"/> to show that a long
    /// table costs a frame only the rows on show.
    /// </summary>
    public int RowsLaidOut { get; private set; }

    /// <summary>
    /// How many times a change of display scale has made the whole screen stale. A scene reports this to
    /// show that a scale is swept once and then laid out from the cache like any other screen.
    /// </summary>
    public int StaleSweeps { get; private set; }

    /// <summary>Whether the last layout laid this widget out again, which names the widgets the counter counted.</summary>
    public bool WasLaidOutAgain(int widget)
    {
        ThrowIfNotAWidget(widget);

        // Stamps are compared for equality, not order, so a stamp that wrapped still reads as another layout.
        return _layoutStamp != 0 && _widgets[widget].LaidOutAt == _layoutStamp;
    }

    /// <summary>
    /// Says that what a widget shows changed while the size it asks for did not, so the next layout lays out
    /// that widget alone: nothing around it has to be placed again.
    /// </summary>
    public void ReportChanged(int widget)
    {
        ThrowIfNotAWidget(widget);
        _widgets[widget].Changed = true;
        MarkTheWayDownTo(widget);
    }

    /// <summary>
    /// Says whether the screen is showing a widget at all, which is what the reading a layout file named
    /// under <see cref="WidgetDef.ShownWhile"/> answers every frame
    /// (<see cref="BoundValues{TView}.ShowsWhile"/>). A widget taken off the screen is given no space by the
    /// container it sits in, is not drawn and takes neither the pointer nor the keyboard; one put back on it
    /// is laid out again on the next layout. A reading that said the same thing last frame changes nothing,
    /// so a screen standing still lays nothing out. Allocates nothing.
    /// </summary>
    internal void ShowOrHide(int widget, bool onScreen)
    {
        ThrowIfNotAWidget(widget);
        if (_widgets[widget].HiddenByItsReading != onScreen)
        {
            return;
        }

        _widgets[widget].HiddenByItsReading = !onScreen;
        ReportChanged(widget);

        // The container has to place its children again: one of them has stopped taking room, or started.
        var parent = _widgets[widget].Parent;
        if (parent != NoParent)
        {
            ReportChanged(parent);
        }
    }

    /// <summary>
    /// Gives a widget another layout to ask for. The next layout lays that widget out again, and the
    /// container holding it too when the new layout would have the container give it another box.
    /// </summary>
    public void SetLayout(int widget, WidgetLayout layout)
    {
        ThrowIfNotAWidget(widget);
        layout.ThrowIfNotALayout();

        var before = _widgets[widget].Layout;
        _widgets[widget].Asked = layout;
        _widgets[widget].Layout = LaidOutUnderItsStyle(widget);
        ReportChanged(widget);

        var parent = _widgets[widget].Parent;
        if (parent != NoParent && AsksForAnotherBox(before, _widgets[widget].Layout))
        {
            ReportChanged(parent);
        }
    }

    /// <summary>Lays the screen out for a target of this many pixels on a display that scales nothing.</summary>
    public void LayOut(int widthInPixels, int heightInPixels) =>
        LayOut(widthInPixels, heightInPixels, UiScale.One);

    /// <summary>
    /// Gives every widget its rectangle for a target of this many pixels at this scale. The screen is laid
    /// out in whole logical units, as many as fit the target, so that the same screen comes out the same at
    /// every resolution; <see cref="PixelRectangleOf"/> turns a rectangle into pixels afterwards. The root
    /// takes the whole screen; each container places its children along its own axis. The walk carries the
    /// widgets still to do on an explicit stack rather than calling itself, so a screen nested a thousand
    /// deep costs no call stack.
    /// </summary>
    public void LayOut(int widthInPixels, int heightInPixels, UiScale scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightInPixels);
        ThrowIfWaitingToBeBound();

        unchecked
        {
            _layoutStamp++;
        }

        WidgetsLaidOutAgain = 0;
        GlyphRunsRebuilt = 0;
        RowsLaidOut = 0;

        // A tree laid out at another scale keeps its logical rectangles, so nothing below can tell that the
        // pixels they come out as, and the glyphs drawn in them, are all of the last scale.
        if (_scale.Denominator != 0 && scale != _scale)
        {
            MakeEverythingStale();
        }

        _scale = scale;

        var screen = new LaidOutRect(0, 0, scale.LogicalOf(widthInPixels), scale.LogicalOf(heightInPixels));
        if (_widgets[Root].Rectangle != screen)
        {
            _widgets[Root].Rectangle = screen;
            _widgets[Root].Changed = true;
        }

        StartTheKindsThatDraw();
        Descend();
    }

    // The descent walks into a widget only when it, something below it, or the clip over it moved, so a
    // subtree nothing changed in costs one read of its top widget. The clip is carried down beside the
    // widgets still to do rather than worked out from each widget's ancestors, which would cost a walk back
    // up to the root per widget.
    private void Descend()
    {
        var waiting = 0;
        _descent[waiting] = Root;
        _descentClips[waiting++] = _widgets[Root].Rectangle;
        while (waiting > 0)
        {
            waiting--;
            var widget = _descent[waiting];
            var clip = _descentClips[waiting];
            var clipMoved = clip != _widgets[widget].LaidOutClip;
            var changed = _widgets[widget].Changed || (clipMoved && ShowsAnotherPartOfItself(widget, clip));
            var changedBelow = _widgets[widget].ChangedBelow;
            _widgets[widget].Changed = false;
            _widgets[widget].ChangedBelow = false;
            _widgets[widget].LaidOutClip = clip;

            if (changed)
            {
                _widgets[widget].LaidOutAt = _layoutStamp;
                WidgetsLaidOutAgain++;
                Arrange(widget, clip);
            }
            else if (!changedBelow && !clipMoved)
            {
                continue;
            }

            waiting = WithTheChildrenOf(widget, waiting, ClipForTheChildrenOf(widget, clip));
        }
    }

    // A widget lays out inside the part of its box its clip shows, so that is what another layout can tell it
    // something else: a clip that moved somewhere the widget does not reach leaves it the work it already did.
    private bool ShowsAnotherPartOfItself(int widget, LaidOutRect clip)
    {
        var box = _widgets[widget].Rectangle;
        return box.IntersectedWith(clip) != box.IntersectedWith(_widgets[widget].LaidOutClip);
    }

    // Only a scroll container cuts its children down; every other container passes its own clip through.
    private LaidOutRect ClipForTheChildrenOf(int widget, LaidOutRect clip) =>
        _widgets[widget].Kind == ScrollKind ? clip.IntersectedWith(ContentBoxOf(widget)) : clip;

    // Every widget and whatever its kind laid out inside it, because a scale reaches all of them and no mark
    // below the root can say so.
    private void MakeEverythingStale()
    {
        for (var widget = 0; widget < Count; widget++)
        {
            _widgets[widget].Changed = true;
        }

        for (var drawn = 0; drawn < _drawnCount; drawn++)
        {
            // A widget still waiting for its state has laid nothing out that could be stale.
            var widget = _drawn[drawn];
            if (_waitingToBeBound is null || _states[widget] is not null)
            {
                _types.TypeOf(_widgets[widget].Kind)!.MakeStale(this, widget);
            }
        }

        StaleSweeps++;
    }

    // Every kind that draws is told the layout is starting, so that a widget the descent skips reports
    // nothing rebuilt rather than last layout's numbers, and one whose own state moved - a table's rows,
    // order or scroll, a text's characters - asks for its widget to be laid out again.
    private void StartTheKindsThatDraw()
    {
        for (var drawn = 0; drawn < _drawnCount; drawn++)
        {
            var widget = _drawn[drawn];
            if (_types.TypeOf(_widgets[widget].Kind)!.StartLayout(this, widget))
            {
                ReportChanged(widget);
            }
        }
    }

    // A descent only walks into a widget whose subtree holds something to lay out, so a change leaves that
    // mark from the root down to it. The walk stops at the first ancestor already marked: the way down to
    // that one was marked when its mark was set.
    private void MarkTheWayDownTo(int widget)
    {
        for (var parent = _widgets[widget].Parent; parent != NoParent; parent = _widgets[parent].Parent)
        {
            if (_widgets[parent].ChangedBelow)
            {
                return;
            }

            _widgets[parent].ChangedBelow = true;
        }
    }

    // Only these say what box a container gives a widget; the rest say what the widget does inside its own.
    private static bool AsksForAnotherBox(WidgetLayout asked, WidgetLayout now) =>
        asked.Width != now.Width
        || asked.Height != now.Height
        || asked.MinimumWidth != now.MinimumWidth
        || asked.MinimumHeight != now.MinimumHeight
        || asked.MaximumWidth != now.MaximumWidth
        || asked.MaximumHeight != now.MaximumHeight
        || asked.Grow != now.Grow
        || asked.Shrink != now.Shrink;

    private void Arrange(int widget, LaidOutRect clip)
    {
        if (_types.TypeOf(_widgets[widget].Kind) is { } type)
        {
            GlyphRunsRebuilt += type.LayOut(this, widget, clip);
            RowsLaidOut += type.RowsOf(this, widget).LaidOut;
        }

        var holder = _widgets[widget];
        if (holder.ChildCount == 0)
        {
            return;
        }

        if (holder.Kind != RowKind && holder.Kind != ColumnKind && holder.Kind != ScrollKind)
        {
            ArrangeTheChildShown(widget, holder);
            return;
        }

        _widgets[widget].ShownChild = EveryChild;
        var reached = _layout.Arrange(
            _widgets,
            holder,
            ContentBoxOf(widget),
            holder.Kind == RowKind,
            holder.ScrollOffset,
            out var scrollLimit);
        if (holder.Kind == ScrollKind)
        {
            _widgets[widget].ScrollOffset = reached;
            _widgets[widget].ScrollLimit = scrollLimit;
        }
    }

    // A kind that is no container shows one of its children at a time: it says which and in what part of
    // itself, and that child is placed there the way a column places an only child, so it keeps its own
    // growing, shrinking and alignment.
    private void ArrangeTheChildShown(int widget, Widget holder)
    {
        var shown = _types.TypeOf(holder.Kind)!.ChildShown(this, widget, out var box);
        if (shown == EveryChild)
        {
            throw new InvalidOperationException(
                $"Widget {widget} is of kind {_types.IdOfKind(holder.Kind)}, which lays no children out. "
                + $"Only {Row}, {Column} and {Scroll} do.");
        }

        if (shown < 0 || shown >= holder.ChildCount)
        {
            throw new InvalidOperationException(
                $"Widget {widget} is of kind {_types.IdOfKind(holder.Kind)} and shows its child {shown}, "
                + $"and it holds {holder.ChildCount} children.");
        }

        _widgets[widget].ShownChild = shown;
        var only = holder;
        only.FirstChild = holder.FirstChild + shown;
        only.ChildCount = 1;
        _layout.Arrange(_widgets, only, box, alongX: false, scrollOffset: 0, out _);
    }

    private int WithTheChildrenOf(int widget, int waiting, LaidOutRect clip)
    {
        var first = _widgets[widget].FirstChild;
        var children = _widgets[widget].ChildCount;
        if (children > 0 && _widgets[widget].ShownChild != EveryChild)
        {
            // The children of a tab nobody chose are laid out, drawn and hit-tested as the tab itself is: not
            // at all.
            first += _widgets[widget].ShownChild;
            children = 1;
        }

        if (waiting + children > _descent.Length)
        {
            Array.Resize(ref _descent, (waiting + children) * 2);
            Array.Resize(ref _descentClips, _descent.Length);
        }

        // Last child first, so that taking them back off the stack walks them in the order they were added,
        // which is the order they are drawn in. A child its own reading hides is left off the stack
        // altogether, so it and everything it holds are laid out, drawn and hit-tested as an unchosen tab is.
        for (var child = children - 1; child >= 0; child--)
        {
            if (_widgets[first + child].HiddenByItsReading)
            {
                continue;
            }

            _descent[waiting] = first + child;
            _descentClips[waiting++] = clip;
        }

        return waiting;
    }

    private static int AtLeastNothing(int size) => size > 0 ? size : 0;
}
