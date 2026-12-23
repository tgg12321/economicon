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

    /// <summary>A widget showing one of the line charts the tree holds.</summary>
    public static NamespacedId LineChart => new("engine:line-chart");

    /// <summary>A widget showing one of the bar charts the tree holds.</summary>
    public static NamespacedId BarChart => new("engine:bar-chart");

    /// <summary>
    /// A container that places its children top to bottom like a column, moves them up by how far it is
    /// scrolled, and clips them to its own content box.
    /// </summary>
    public static NamespacedId Scroll => new("engine:scroll");

    private const int NoParent = -1;
    private const int RowKind = 0;
    private const int ColumnKind = 1;
    private const int TableKind = 2;
    private const int ScrollKind = 3;
    private const int LineChartKind = 4;
    private const int BarChartKind = 5;

    private readonly WidgetKinds _kinds = new(Row, Column, Table, Scroll, LineChart, BarChart);
    private Widget[] _widgets = new Widget[8];
    private TableWidget[] _tables = [];
    private int[] _tableWidgets = [];
    private LineChartWidget[] _charts = [];
    private BarChartWidget[] _barCharts = [];
    private int[] _scrollOffsets = [];
    private int[] _descent = new int[16];
    private LaidOutRect[] _descentClips = new LaidOutRect[16];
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
    /// How far the content of a scroll container has been moved up, in logical units, as it stood after the
    /// last layout brought it inside the content. Nothing else reads it: a scroll offset is presentation
    /// state, never saved and never hashed.
    /// </summary>
    public int ScrollOffsetOf(int widget) => _scrollOffsets[ScrollPayloadOf(widget)];

    /// <summary>
    /// Scrolls a container's content to an offset, which the next layout brings inside the content: an offset
    /// above the first child or past the last one stops at that end.
    /// </summary>
    public void ScrollTo(int widget, int offset)
    {
        _scrollOffsets[ScrollPayloadOf(widget)] = offset;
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
    /// Writes this screen into a frame of a draw list, each widget under the clip of the scroll containers
    /// above it, in the order the widgets were added, so a child is drawn over its parent. Tables and line
    /// charts are what draw anything so far, and <paramref name="tints"/> is the colours every table is drawn
    /// in; a chart carries its own <see cref="LineChartWidget.Style"/>.
    /// </summary>
    public void WriteDrawList(UiDrawList list, TableTints tints)
    {
        ArgumentNullException.ThrowIfNull(list);
        for (var widget = 0; widget < Count; widget++)
        {
            if (_widgets[widget].Kind == TableKind)
            {
                list.ClipTo(ClipOf(widget));
                _tables[_widgets[widget].Payload].WriteDrawList(list, tints);
            }
            else if (_widgets[widget].Kind == LineChartKind)
            {
                ThrowIfThereAreNoPixelsYet();

                // A chart clips its own layers: its series are cut to the plot and everything else to the
                // clip the containers above it give it.
                _charts[_widgets[widget].Payload]
                    .WriteDrawList(list, _scale, _widgets[widget].Rectangle, ClipOf(widget));
            }
            else if (_widgets[widget].Kind == BarChartKind)
            {
                ThrowIfThereAreNoPixelsYet();
                _barCharts[_widgets[widget].Payload]
                    .WriteDrawList(list, _scale, _widgets[widget].Rectangle, ClipOf(widget));
            }
        }
    }

    /// <summary>Takes a table into the tree and answers the payload a widget of the table kind shows it by.</summary>
    public int PayloadForTable(TableWidget table)
    {
        ArgumentNullException.ThrowIfNull(table);
        Array.Resize(ref _tables, _tables.Length + 1);
        _tables[^1] = table;
        return _tables.Length - 1;
    }

    /// <summary>Takes a chart into the tree and answers the payload a widget of the chart kind shows it by.</summary>
    public int PayloadForChart(LineChartWidget chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        Array.Resize(ref _charts, _charts.Length + 1);
        _charts[^1] = chart;
        return _charts.Length - 1;
    }

    /// <summary>Takes a bar chart into the tree and answers the payload a widget of that kind shows it by.</summary>
    public int PayloadForBarChart(BarChartWidget chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        Array.Resize(ref _barCharts, _barCharts.Length + 1);
        _barCharts[^1] = chart;
        return _barCharts.Length - 1;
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
        else if (kind == ScrollKind)
        {
            Array.Resize(ref _scrollOffsets, _scrollOffsets.Length + 1);
            _widgets[widget].Payload = _scrollOffsets.Length - 1;
        }

        // The widget has never been laid out, and its parent has one more child to place.
        ReportChanged(widget);
        ReportChanged(parent);
        return widget;
    }

    private void ThrowIfNotThePayloadOf(int kind, int payload)
    {
        if (kind == ScrollKind && payload != NoPayload)
        {
            throw new ArgumentException(
                $"A widget of kind {Scroll} keeps the scroll offset itself, so it takes no payload.",
                nameof(payload));
        }

        if (kind == TableKind)
        {
            ThrowIfNotOneOf(payload, _tables.Length, Table, nameof(PayloadForTable), "a table");
        }
        else if (kind == LineChartKind)
        {
            ThrowIfNotOneOf(payload, _charts.Length, LineChart, nameof(PayloadForChart), "a chart");
        }
        else if (kind == BarChartKind)
        {
            ThrowIfNotOneOf(payload, _barCharts.Length, BarChart, nameof(PayloadForBarChart), "a chart");
        }
    }

    // A kind that keeps something beside the tree needs the payload that something was taken in under, which
    // is a number below how many of them the tree holds.
    private static void ThrowIfNotOneOf(int payload, int held, NamespacedId kind, string takenIn, string what)
    {
        if (payload == NoPayload)
        {
            throw new ArgumentException(
                $"A widget of kind {kind} shows {what}, so it needs the payload {takenIn} answered for one.",
                nameof(payload));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(payload, nameof(payload));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(payload, held, nameof(payload));
    }

    private void ThrowIfThereAreNoPixelsYet()
    {
        if (_scale.Denominator == 0)
        {
            throw new InvalidOperationException(
                $"This tree has no pixels yet: it has not been laid out. Call {nameof(LayOut)} first.");
        }
    }

    private int ScrollPayloadOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        if (_widgets[widget].Kind != ScrollKind)
        {
            throw new ArgumentException(
                $"Widget {widget} is of kind {_kinds.IdOf(_widgets[widget].Kind)}, which does not scroll. "
                + $"Only {Scroll} does.",
                nameof(widget));
        }

        return _widgets[widget].Payload;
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
