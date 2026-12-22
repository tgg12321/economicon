// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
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

    private const int RowKind = 0;
    private const int ColumnKind = 1;
    private const int TableKind = 2;

    private NamespacedId[] _kinds = [Row, Column, Table];
    private Widget[] _widgets = new Widget[8];
    private TableWidget[] _tables = [];
    private int[] _descent = new int[16];

    public WidgetTree()
    {
        _widgets[Root] = new Widget { Kind = ColumnKind, Payload = NoPayload };
        Count = 1;
    }

    public int Count { get; private set; }

    /// <summary>Answers the index this tree knows a kind by, registering the kind the first time it is asked.</summary>
    public int KindFor(NamespacedId id)
    {
        for (var kind = 0; kind < _kinds.Length; kind++)
        {
            if (_kinds[kind].Equals(id))
            {
                return kind;
            }
        }

        Array.Resize(ref _kinds, _kinds.Length + 1);
        _kinds[^1] = id;
        return _kinds.Length - 1;
    }

    /// <summary>Answers the id a kind index stands for, which is what anything outside this run reads.</summary>
    public NamespacedId IdOfKind(int kind)
    {
        ThrowIfNotAKind(kind);
        return _kinds[kind];
    }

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

    public LaidOutRect RectangleOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _widgets[widget].Rectangle;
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
        ThrowIfNotAKind(kind);
        ThrowIfNotALayout(layout);
        ThrowIfNotThePayloadOf(kind, payload);
        ThrowIfTheChildrenWouldNotBeOneSpan(parent);

        if (Count == _widgets.Length)
        {
            Array.Resize(ref _widgets, _widgets.Length * 2);
        }

        var widget = Count++;
        _widgets[widget] = new Widget { Kind = kind, Payload = payload, Layout = layout };

        ref var holder = ref _widgets[parent];
        if (holder.ChildCount == 0)
        {
            holder.FirstChild = widget;
        }

        holder.ChildCount++;
        return widget;
    }

    /// <summary>
    /// Gives every widget its rectangle for a screen of this size. The root takes the whole screen; each
    /// container places its children along its own axis. The walk carries the widgets still to do on an
    /// explicit stack rather than calling itself, so a screen nested a thousand deep costs no call stack.
    /// </summary>
    public void LayOut(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        _widgets[Root].Rectangle = new LaidOutRect(0, 0, width, height);

        var waiting = 0;
        _descent[waiting++] = Root;
        while (waiting > 0)
        {
            var widget = _descent[--waiting];
            Arrange(widget);
            waiting = WithTheChildrenOf(widget, waiting);
        }
    }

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
                $"Widget {widget} is of kind {_kinds[holder.Kind]}, which lays no children out. "
                + $"Only {Row} and {Column} do.");
        }

        var padding = holder.Layout.Padding;
        var x = holder.Rectangle.X + padding.Left;
        var y = holder.Rectangle.Y + padding.Top;
        var inside = new LaidOutRect(
            x,
            y,
            AtLeastNothing(holder.Rectangle.Width - padding.Left - padding.Right),
            AtLeastNothing(holder.Rectangle.Height - padding.Top - padding.Bottom));

        for (var child = holder.FirstChild; child < holder.FirstChild + holder.ChildCount; child++)
        {
            var asked = _widgets[child].Layout;
            var childWidth = asked.Width > 0 ? asked.Width : inside.Width;
            var childHeight = asked.Height > 0 ? asked.Height : inside.Height;
            _widgets[child].Rectangle = new LaidOutRect(x, y, childWidth, childHeight);

            if (holder.Kind == RowKind)
            {
                x += childWidth + holder.Layout.Gap;
            }
            else
            {
                y += childHeight + holder.Layout.Gap;
            }
        }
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

    private static void ThrowIfNotALayout(WidgetLayout layout)
    {
        ThrowIfBelowZero(layout.Width, nameof(layout.Width));
        ThrowIfBelowZero(layout.Height, nameof(layout.Height));
        ThrowIfBelowZero(layout.Gap, nameof(layout.Gap));
        ThrowIfBelowZero(layout.Padding.Left, "Padding.Left");
        ThrowIfBelowZero(layout.Padding.Top, "Padding.Top");
        ThrowIfBelowZero(layout.Padding.Right, "Padding.Right");
        ThrowIfBelowZero(layout.Padding.Bottom, "Padding.Bottom");
    }

    private static void ThrowIfBelowZero(int size, string property)
    {
        if (size < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(size), size, $"A widget's {property} cannot be below zero.");
        }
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

    private void ThrowIfNotAKind(int kind)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(kind);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(kind, _kinds.Length);
    }

    private void ThrowIfNotAWidget(int widget)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(widget);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(widget, Count);
    }

    [StructLayout(LayoutKind.Auto)]
    private struct Widget
    {
        public int FirstChild;
        public int ChildCount;
        public int Kind;
        public int Payload;
        public WidgetLayout Layout;
        public LaidOutRect Rectangle;
    }
}
