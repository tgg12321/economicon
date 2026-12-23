// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The widgets of one screen, in one flat array: a parent comes before its children and all of a parent's
/// children sit in one span of it, so laying the screen out walks memory forwards and allocates nothing once
/// the tree is built. A widget carries the kind it is and the state that kind reads, so a kind a mod
/// registers needs no change here.
/// </summary>
public sealed partial class WidgetTree
{
    /// <summary>The widget every screen starts with: a column holding everything else.</summary>
    public const int Root = 0;

    // The kinds below are properties and not static fields: a presentation assembly holds no static state of
    // its own, so that one process can show many worlds.

    /// <summary>A container that places its children left to right.</summary>
    public static NamespacedId Row => new("engine:row");

    /// <summary>A container that places its children top to bottom.</summary>
    public static NamespacedId Column => new("engine:column");

    /// <summary>A widget showing one <see cref="TableWidget"/>.</summary>
    public static NamespacedId Table => new("engine:table");

    /// <summary>A widget showing one <see cref="TextWidget"/>, wrapped inside the box it is given.</summary>
    public static NamespacedId Text => new("engine:text");

    /// <summary>A widget showing one <see cref="ButtonWidget"/>: a face, a label and what the pointer does.</summary>
    public static NamespacedId Button => new("engine:button");

    /// <summary>
    /// A container that places its children top to bottom like a column, moves them up by how far it is
    /// scrolled, and clips them to its own content box.
    /// </summary>
    public static NamespacedId Scroll => new("engine:scroll");

    private const int NoParent = -1;
    private const int RowKind = 0;
    private const int ColumnKind = 1;
    private const int ScrollKind = 2;

    private readonly WidgetTypes _types;
    private Widget[] _widgets = new Widget[8];
    private object?[] _states = new object?[8];
    private int[] _drawn = [];
    private int _drawnCount;
    private int[] _descent = new int[16];
    private LaidOutRect[] _descentClips = new LaidOutRect[16];
    private UiScale _scale;
    private int _layoutStamp;
    private int _serials;
    private WidgetHandle _hovered;
    private WidgetHandle _pressed;
    private readonly FlexibleLayout _layout = new();

    /// <summary>A screen showing only the kinds the engine registers.</summary>
    public WidgetTree()
        : this(new WidgetTypes())
    {
    }

    /// <summary>
    /// A screen showing the kinds of one registry, which is where a mod's kinds come from. One registry can
    /// be shared by every screen a game shows: a kind holds no state of its own, the tree holds it.
    /// </summary>
    public WidgetTree(WidgetTypes types)
    {
        ArgumentNullException.ThrowIfNull(types);
        _types = types;
        _widgets[Root] = new Widget
        {
            Kind = ColumnKind,
            Parent = NoParent,
            Serial = ++_serials,
            Changed = true,
        };
        Count = 1;
    }

    public int Count { get; private set; }

    /// <summary>The kinds this screen can show, which a mod registers its own into.</summary>
    public WidgetTypes Types => _types;

    /// <summary>Answers the index this tree knows a kind by. An ID nobody registered is refused.</summary>
    public int KindFor(NamespacedId id) => _types.KindFor(id);

    /// <summary>Answers the id a kind index stands for, which is what anything outside this run reads.</summary>
    public NamespacedId IdOfKind(int kind) => _types.IdOfKind(kind);

    public int KindOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _widgets[widget].Kind;
    }

    /// <summary>
    /// The state a widget's kind reads: the table a table widget shows, the text a text widget lays out, and
    /// whatever a mod's kind keeps for one of its own widgets. A widget holding nothing, or holding something
    /// else, is refused by name rather than read as the wrong thing.
    /// </summary>
    public T StateOf<T>(int widget)
        where T : class
    {
        ThrowIfNotAWidget(widget);
        if (_states[widget] is T state)
        {
            return state;
        }

        var holding = _states[widget] is null ? "nothing" : $"a {_states[widget]!.GetType().Name}";
        throw new InvalidOperationException(
            $"Widget {widget} is of kind {IdOfKind(_widgets[widget].Kind)} and holds {holding}, so it cannot "
            + $"be read as a {typeof(T).Name}.");
    }

    public int ChildCountOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _widgets[widget].ChildCount;
    }

    public int ChildOf(int widget, int child)
    {
        ThrowIfNotAWidget(widget);
        ArgumentOutOfRangeException.ThrowIfNegative(child);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(child, _widgets[widget].ChildCount);
        return _widgets[widget].FirstChild + child;
    }

    /// <summary>Where a widget sits in logical units, the same at every resolution.</summary>
    public LaidOutRect RectangleOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _widgets[widget].Rectangle;
    }

    /// <summary>The box inside a widget: its own rectangle, inside its padding. What it draws goes here.</summary>
    public LaidOutRect ContentBoxOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        var box = _widgets[widget].Rectangle;
        var padding = _widgets[widget].Layout.Padding;
        return new LaidOutRect(
            box.X + padding.Left,
            box.Y + padding.Top,
            AtLeastNothing(box.Width - padding.Left - padding.Right),
            AtLeastNothing(box.Height - padding.Top - padding.Bottom));
    }

    /// <summary>
    /// Where a widget sits in the pixels of the target it was last laid out for: each edge of its logical
    /// rectangle rounded once, so that widgets sharing a logical edge share its pixel too.
    /// </summary>
    public LaidOutRect PixelRectangleOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return PixelsOf(_widgets[widget].Rectangle);
    }

    /// <summary>
    /// Where a logical rectangle of this screen sits in the pixels of the target it was last laid out for,
    /// rounded the same way a widget's own rectangle is. What a widget lays out inside itself, such as a
    /// table's cells, is in the same logical units as the tree, and this is how it reaches pixels.
    /// </summary>
    public LaidOutRect PixelsOf(LaidOutRect logical)
    {
        ThrowIfThereAreNoPixelsYet();
        return _scale.PixelsOf(logical);
    }

    /// <summary>
    /// A hold on a widget that outlives the screen being rebuilt: the index together with the number this
    /// tree gave that widget, which it never gives out again.
    /// </summary>
    public WidgetHandle HandleOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return new WidgetHandle(widget, _widgets[widget].Serial);
    }

    /// <summary>
    /// The widget a handle holds, or <see cref="NoWidget"/> when that widget is gone: a rebuild hands the
    /// index to another widget, and the number says that it is another widget.
    /// </summary>
    public int WidgetOf(WidgetHandle handle) =>
        handle.Widget >= 0 && handle.Widget < Count && _widgets[handle.Widget].Serial == handle.Serial
            ? handle.Widget
            : NoWidget;

    /// <summary>Whether the pointer is over this widget, as the last report of where it is left things.</summary>
    public bool IsHovered(int widget)
    {
        ThrowIfNotAWidget(widget);
        return WidgetOf(_hovered) == widget;
    }

    /// <summary>Whether this widget is being pressed, as the last report of the pointer's button left things.</summary>
    public bool IsPressed(int widget)
    {
        ThrowIfNotAWidget(widget);
        return WidgetOf(_pressed) == widget;
    }

    /// <summary>Whether a widget's kind answers the pointer at all. A container does not; a button does.</summary>
    public bool TakesPointer(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _types.TypeOf(_widgets[widget].Kind)?.TakesPointer(this, widget) ?? false;
    }

    /// <summary>Says the pointer is over this widget, which changes what it is drawn like and lays out nothing.</summary>
    public void ReportHovered(int widget) => _hovered = HandleOf(widget);

    /// <summary>Says the pointer is over no widget of this screen.</summary>
    public void ReportNothingHovered() => _hovered = WidgetHandle.None;

    /// <summary>Says this widget is being pressed, which changes what it is drawn like and lays out nothing.</summary>
    public void ReportPressed(int widget) => _pressed = HandleOf(widget);

    /// <summary>Says nothing is being pressed any more.</summary>
    public void ReportReleased() => _pressed = WidgetHandle.None;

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
            if (type is not null)
            {
                list.ClipTo(clip);
                type.WriteDrawList(this, widget, list, looks);
            }

            waiting = WithTheChildrenOf(widget, waiting, ClipForTheChildrenOf(widget, clip));
        }
    }

    /// <summary>
    /// Adds a widget of one kind under a parent, holding the state that kind reads. All of a parent's
    /// children must be added together: the tree keeps them in one span so that laying out reads them in
    /// order.
    /// </summary>
    public int Add(int parent, int kind, WidgetLayout layout, object? state = null)
    {
        ThrowIfNotAWidget(parent);
        _types.ThrowIfNotAKind(kind);
        layout.ThrowIfNotALayout();
        ThrowIfTheKindKeepsNoState(kind, state);
        ThrowIfTheChildrenWouldNotBeOneSpan(parent);

        if (Count == _widgets.Length)
        {
            Array.Resize(ref _widgets, _widgets.Length * 2);
            Array.Resize(ref _states, _widgets.Length);
        }

        var widget = Count++;
        _widgets[widget] = new Widget
        {
            Kind = kind,
            Layout = layout,
            Parent = parent,
            Serial = ++_serials,
        };
        _states[widget] = state;

        ref var holder = ref _widgets[parent];
        if (holder.ChildCount == 0)
        {
            holder.FirstChild = widget;
        }

        holder.ChildCount++;

        if (_types.TypeOf(kind) is not null)
        {
            TakeIntoTheDrawn(widget);
        }

        // The widget has never been laid out, and its parent has one more child to place.
        ReportChanged(widget);
        ReportChanged(parent);
        return widget;
    }

    /// <summary>
    /// Empties the screen back to its root, so the next frame can build it again. The indexes are handed out
    /// again from the start; the numbers behind <see cref="WidgetHandle"/> are not, so what the pointer was
    /// over, what was pressed and what was selected before the rebuild hold nothing afterwards rather than
    /// holding whichever widget took the index.
    /// </summary>
    public void Clear()
    {
        Array.Clear(_states, 0, Count);
        _widgets[Root] = new Widget
        {
            Kind = ColumnKind,
            Parent = NoParent,
            Serial = _widgets[Root].Serial,
            Rectangle = _widgets[Root].Rectangle,
            Changed = true,
        };
        Count = 1;
        _drawnCount = 0;
    }

    private void TakeIntoTheDrawn(int widget)
    {
        if (_drawnCount == _drawn.Length)
        {
            Array.Resize(ref _drawn, _drawn.Length == 0 ? 4 : _drawn.Length * 2);
        }

        _drawn[_drawnCount++] = widget;
    }

    private void ThrowIfTheKindKeepsNoState(int kind, object? state)
    {
        if (state is null || _types.TypeOf(kind) is not null)
        {
            return;
        }

        throw new ArgumentException(
            $"A widget of kind {_types.IdOfKind(kind)} is laid out and drawn by the tree itself, so it keeps "
            + "no state of its own.",
            nameof(state));
    }

    private void ThrowIfThereAreNoPixelsYet()
    {
        if (_scale.Denominator == 0)
        {
            throw new InvalidOperationException(
                $"This tree has no pixels yet: it has not been laid out. Call {nameof(LayOut)} first.");
        }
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

    private void ThrowIfTheChildrenWouldNotBeOneSpan(int parent)
    {
        var holder = _widgets[parent];
        if (holder.ChildCount > 0 && holder.FirstChild + holder.ChildCount != Count)
        {
            throw new InvalidOperationException(
                $"Widget {parent} already has children before widget {Count}, so its children would not be "
                + "one span. Add all of a widget's children together.");
        }
    }

    private void ThrowIfNotAWidget(int widget)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(widget);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(widget, Count);
    }
}
