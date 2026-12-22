// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The widgets of one screen, in one flat array: a parent comes before its children and all of a parent's
/// children sit in one span of it, so laying the screen out walks memory forwards and allocates nothing once
/// the tree is built. A widget carries the kind it is and an index into whatever that kind keeps beside the
/// tree, so a kind a mod registers needs no change here.
/// </summary>
public sealed class WidgetTree
{
    /// <summary>The widget every screen starts with: a column holding everything else.</summary>
    public const int Root = 0;

    /// <summary>What a widget of a kind that keeps nothing beside the tree carries as its payload.</summary>
    public const int NoPayload = -1;

    // The kinds below are properties and not static fields: a presentation assembly holds no static state of
    // its own, so that one process can show many worlds.

    /// <summary>A container that places its children left to right.</summary>
    public static NamespacedId Row => new("engine:row");

    /// <summary>A container that places its children top to bottom.</summary>
    public static NamespacedId Column => new("engine:column");

    /// <summary>A widget showing one of the tables the tree holds.</summary>
    public static NamespacedId Table => new("engine:table");

    private const int NoParent = -1;
    private const int RowKind = 0;
    private const int ColumnKind = 1;
    private const int TableKind = 2;

    private readonly WidgetKinds _kinds = new(Row, Column, Table);
    private Widget[] _widgets = new Widget[8];
    private TableWidget[] _tables = [];
    private int[] _tableWidgets = [];
    private int[] _descent = new int[16];
    private UiScale _scale;
    private int _layoutStamp;
    private readonly FlexibleLayout _layout = new();

    public WidgetTree()
    {
        _widgets[Root] = new Widget { Kind = ColumnKind, Payload = NoPayload, Parent = NoParent, Changed = true };
        Count = 1;
    }

    public int Count { get; private set; }

    /// <summary>
    /// How many widgets the last layout laid out again. A layout of a tree nothing changed in answers zero;
    /// a scene or the CLI reports this to show that only what changed was worked on.
    /// </summary>
    public int WidgetsLaidOutAgain { get; private set; }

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
    /// Gives a widget another layout to ask for. The next layout lays that widget out again, and the
    /// container holding it too when the new layout would have the container give it another box.
    /// </summary>
    public void SetLayout(int widget, WidgetLayout layout)
    {
        ThrowIfNotAWidget(widget);
        layout.ThrowIfNotALayout();

        var asked = _widgets[widget].Layout;
        _widgets[widget].Layout = layout;
        ReportChanged(widget);

        var parent = _widgets[widget].Parent;
        if (parent != NoParent && AsksForAnotherBox(asked, layout))
        {
            ReportChanged(parent);
        }
    }

    /// <summary>Answers the index this tree knows a kind by, registering the kind the first time it is asked.</summary>
    public int KindFor(NamespacedId id) => _kinds.For(id);

    /// <summary>Answers the id a kind index stands for, which is what anything outside this run reads.</summary>
    public NamespacedId IdOfKind(int kind) => _kinds.IdOf(kind);

    public int KindOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _widgets[widget].Kind;
    }

    public int PayloadOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _widgets[widget].Payload;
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

    /// <summary>
    /// Where a widget sits in the pixels of the target it was last laid out for: each edge of its logical
    /// rectangle rounded once, so that widgets sharing a logical edge share its pixel too.
    /// </summary>
    public LaidOutRect PixelRectangleOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        if (_scale.Denominator == 0)
        {
            throw new InvalidOperationException(
                $"This tree has no pixels yet: it has not been laid out. Call {nameof(LayOut)} first.");
        }

        return _scale.PixelsOf(_widgets[widget].Rectangle);
    }

    /// <summary>Takes a table into the tree and answers the payload a widget of the table kind shows it by.</summary>
    public int PayloadForTable(TableWidget table)
    {
        ArgumentNullException.ThrowIfNull(table);
        Array.Resize(ref _tables, _tables.Length + 1);
        _tables[^1] = table;
        return _tables.Length - 1;
    }

    /// <summary>
    /// Adds a widget of one kind under a parent. All of a parent's children must be added together: the tree
    /// keeps them in one span so that laying out reads them in order.
    /// </summary>
    public int Add(int parent, int kind, WidgetLayout layout, int payload = NoPayload)
    {
        ThrowIfNotAWidget(parent);
        _kinds.ThrowIfNotAKind(kind);
        layout.ThrowIfNotALayout();
        ThrowIfNotThePayloadOf(kind, payload);
        ThrowIfTheChildrenWouldNotBeOneSpan(parent);

        if (Count == _widgets.Length)
        {
            Array.Resize(ref _widgets, _widgets.Length * 2);
        }

        var widget = Count++;
        _widgets[widget] = new Widget { Kind = kind, Payload = payload, Layout = layout, Parent = parent };

        ref var holder = ref _widgets[parent];
        if (holder.ChildCount == 0)
        {
            holder.FirstChild = widget;
        }

        holder.ChildCount++;

        if (kind == TableKind)
        {
            Array.Resize(ref _tableWidgets, _tableWidgets.Length + 1);
            _tableWidgets[^1] = widget;
        }

        // The widget has never been laid out, and its parent has one more child to place.
        ReportChanged(widget);
        ReportChanged(parent);
        return widget;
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

        unchecked
        {
            _layoutStamp++;
        }

        WidgetsLaidOutAgain = 0;
        _scale = scale;

        var screen = new LaidOutRect(0, 0, scale.LogicalOf(widthInPixels), scale.LogicalOf(heightInPixels));
        if (_widgets[Root].Rectangle != screen)
        {
            _widgets[Root].Rectangle = screen;
            _widgets[Root].Changed = true;
        }

        StartTheTables();
        Descend();
    }

    // The descent walks into a widget only when it or something below it must be laid out again, so a
    // subtree nothing changed in costs one read of its top widget.
    private void Descend()
    {
        var waiting = 0;
        _descent[waiting++] = Root;
        while (waiting > 0)
        {
            var widget = _descent[--waiting];
            var changed = _widgets[widget].Changed;
            var changedBelow = _widgets[widget].ChangedBelow;
            _widgets[widget].Changed = false;
            _widgets[widget].ChangedBelow = false;

            if (changed)
            {
                _widgets[widget].LaidOutAt = _layoutStamp;
                WidgetsLaidOutAgain++;
                Arrange(widget);
            }
            else if (!changedBelow)
            {
                continue;
            }

            waiting = WithTheChildrenOf(widget, waiting);
        }
    }

    // Every table starts the layout, so that one it skips reports nothing rebuilt rather than last layout's
    // numbers, and a table whose rows, order or scroll moved asks for its widget to be laid out again.
    private void StartTheTables()
    {
        foreach (var widget in _tableWidgets)
        {
            var table = _tables[_widgets[widget].Payload];
            table.StartLayout();
            if (table.MustLayOutAgain())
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

    private void Arrange(int widget)
    {
        var holder = _widgets[widget];
        if (holder.Kind == TableKind)
        {
            _tables[holder.Payload].LayOut(holder.Rectangle);
        }

        if (holder.ChildCount == 0)
        {
            return;
        }

        if (holder.Kind != RowKind && holder.Kind != ColumnKind)
        {
            throw new InvalidOperationException(
                $"Widget {widget} is of kind {_kinds.IdOf(holder.Kind)}, which lays no children out. "
                + $"Only {Row} and {Column} do.");
        }

        var padding = holder.Layout.Padding;
        var inside = new LaidOutRect(
            holder.Rectangle.X + padding.Left,
            holder.Rectangle.Y + padding.Top,
            AtLeastNothing(holder.Rectangle.Width - padding.Left - padding.Right),
            AtLeastNothing(holder.Rectangle.Height - padding.Top - padding.Bottom));
        _layout.Arrange(_widgets, holder, inside, holder.Kind == RowKind);
    }

    private int WithTheChildrenOf(int widget, int waiting)
    {
        var first = _widgets[widget].FirstChild;
        var children = _widgets[widget].ChildCount;
        if (waiting + children > _descent.Length)
        {
            Array.Resize(ref _descent, (waiting + children) * 2);
        }

        for (var child = 0; child < children; child++)
        {
            _descent[waiting++] = first + child;
        }

        return waiting;
    }

    private static int AtLeastNothing(int size) => size > 0 ? size : 0;

    private void ThrowIfNotThePayloadOf(int kind, int payload)
    {
        if (kind != TableKind)
        {
            return;
        }

        if (payload == NoPayload)
        {
            throw new ArgumentException(
                $"A widget of kind {Table} shows a table, so it needs the payload {nameof(PayloadForTable)} "
                + "answered for one.",
                nameof(payload));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(payload);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(payload, _tables.Length);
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
