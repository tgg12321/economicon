// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The widgets of one screen, in one flat array: a parent comes before its children and all of a parent's
/// children sit in one span of it, so laying the screen out walks memory forwards and allocates nothing once
/// the tree is built. A widget carries the kind it is and an index into whatever that kind keeps beside the
/// tree, so a kind a mod registers needs no change here.
/// </summary>
public sealed partial class WidgetTree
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
