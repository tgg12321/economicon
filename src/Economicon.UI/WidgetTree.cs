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

    /// <summary>
    /// What <see cref="WidgetType.ChildShown"/> answers for a kind that shows all of a widget's children,
    /// which every container does.
    /// </summary>
    public const int EveryChild = -1;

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

    /// <summary>A widget showing one <see cref="ListWidget"/>: the rows of a one-column source.</summary>
    public static NamespacedId List => new("engine:list");

    /// <summary>A widget showing one <see cref="CheckboxWidget"/>: a box, a label and whether it is on.</summary>
    public static NamespacedId Checkbox => new("engine:checkbox");

    /// <summary>
    /// A widget showing one <see cref="TabsWidget"/>: a strip of headers and, under it, the content of the
    /// chosen tab, which is one of the widget's children.
    /// </summary>
    public static NamespacedId Tabs => new("engine:tabs");

    /// <summary>
    /// A widget showing one <see cref="TextFieldWidget"/>: a line of text the player types in, with a caret
    /// and a selection of its own.
    /// </summary>
    public static NamespacedId TextField => new("engine:text-field");

    /// <summary>
    /// A widget showing one <see cref="NumberFieldWidget"/>: a text field whose text is read as one of the
    /// engine's exact numbers, marked while it holds something the field's range does not.
    /// </summary>
    public static NamespacedId NumberField => new("engine:number-field");

    /// <summary>
    /// A widget showing one <see cref="TooltipWidget"/>: a note that opens over everything else once the
    /// pointer has rested on the widget it belongs to.
    /// </summary>
    public static NamespacedId Tooltip => new("engine:tooltip");

    /// <summary>A widget showing one <see cref="LineChartWidget"/>: a plot, its axes and its series.</summary>
    public static NamespacedId LineChart => new("engine:line-chart");

    /// <summary>A widget showing one <see cref="BarChartWidget"/>: a plot, its axes and one bar a value.</summary>
    public static NamespacedId BarChart => new("engine:bar-chart");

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

    // The ID each widget was added under, or null for one added without one, whose ID is derived from its
    // place in the tree when it is asked for (WidgetTree.Ids). A parallel array and not a field of Widget:
    // the widgets are swept every layout, and a reference in them would make the garbage collector walk the
    // whole array each time it looked at this screen.
    private string?[] _ids = new string?[8];

    // Every ID a screen gave, so that a lookup by one costs no walk and a second widget under the same ID is
    // refused. Never enumerated: what is written out is read from the widgets in order.
    private readonly Dictionary<string, int> _named = new(StringComparer.Ordinal);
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
    private WidgetHandle _holdingThePointer;

    // The widget whose press this frame belongs to, which its kind is offered the frame for. An index and
    // not a handle: it is read inside the one report that set it and never outlives it.
    private int _pressing = NoWidget;
    private WidgetHandle _focused;
    private long _hoveredSince;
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
            ShownChild = EveryChild,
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

    /// <summary>
    /// The widget holding this one, or <see cref="NoWidget"/> for the root, which nothing holds.
    /// </summary>
    public int ParentOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return widget == Root ? NoWidget : _widgets[widget].Parent;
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

    /// <summary>
    /// What a widget says: the label of a button or a checkbox, the run a text widget lays out, the text in a
    /// field, the note of a tooltip. Nothing for a container, and nothing for a kind whose content is rows.
    /// The run belongs to the widget and is good only until it is next changed.
    /// </summary>
    public ReadOnlySpan<char> TextOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        var type = _types.TypeOf(_widgets[widget].Kind);
        return type is null ? default : type.TextOf(this, widget);
    }

    /// <summary>
    /// Whether a widget is turned on, so that the pointer and the keyboard reach it. A kind that cannot be
    /// turned off is always on, and so is a container.
    /// </summary>
    public bool IsEnabled(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _types.TypeOf(_widgets[widget].Kind)?.IsEnabled(this, widget) ?? true;
    }

    /// <summary>Whether a widget's kind answers the pointer at all. A container does not; a button does.</summary>
    public bool TakesPointer(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _types.TypeOf(_widgets[widget].Kind)?.TakesPointer(this, widget) ?? false;
    }

    /// <summary>
    /// Adds a widget of one kind under a parent, holding the state that kind reads, under the ID it is
    /// named by inside this screen. All of a parent's children must be added together: the tree keeps them
    /// in one span so that laying out reads them in order.
    ///
    /// <para>
    /// The ID is what an agent drives the widget by (see <see cref="IdOf"/>). A widget added without one is
    /// named by its place in the tree instead. An ID another widget of this screen was added under, a blank
    /// one, or one starting with <c>/</c>, which is how a place is written, is refused.
    /// </para>
    /// </summary>
    public int Add(int parent, int kind, WidgetLayout layout, object? state = null, string? id = null)
    {
        ThrowIfNotAWidget(parent);
        _types.ThrowIfNotAKind(kind);
        layout.ThrowIfNotALayout();
        ThrowIfTheKindKeepsNoState(kind, state);
        ThrowIfTheChildrenWouldNotBeOneSpan(parent);
        if (id is not null)
        {
            ThrowIfNotAnId(id);
        }

        if (Count == _widgets.Length)
        {
            Array.Resize(ref _widgets, _widgets.Length * 2);
            Array.Resize(ref _states, _widgets.Length);
            Array.Resize(ref _ids, _widgets.Length);
        }

        var widget = Count++;
        _widgets[widget] = new Widget
        {
            Kind = kind,
            Layout = layout,
            Parent = parent,
            Serial = ++_serials,
            ShownChild = EveryChild,
        };
        _states[widget] = state;
        TakeTheId(widget, id);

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
        Array.Clear(_ids, 0, Count);
        _named.Clear();
        _widgets[Root] = new Widget
        {
            Kind = ColumnKind,
            Parent = NoParent,
            Serial = _widgets[Root].Serial,
            Rectangle = _widgets[Root].Rectangle,
            ShownChild = EveryChild,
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
