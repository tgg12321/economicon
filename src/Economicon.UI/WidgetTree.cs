// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// The widgets of a screen, kept between frames in one flat array with each parent's children in one span of
/// it. A parent always sits before its children, so laying the screen out is a single pass over the array
/// and allocates nothing once the tree is built.
/// </summary>
public sealed class WidgetTree
{
    /// <summary>The widget every tree starts with: the whole area the screen is laid out in.</summary>
    public const int Root = 0;

    private Widget[] _widgets = new Widget[8];
    private TableWidget[] _tables = [];

    /// <summary>A new tree of nothing but its root.</summary>
    public WidgetTree()
    {
        Count = 1;
    }

    /// <summary>How many widgets the tree holds, the root included.</summary>
    public int Count { get; private set; }

    /// <summary>
    /// Adds a table as the next child of <paramref name="parent"/> and answers the widget it became. A
    /// parent's children go in together: adding one after another parent's children have started would break
    /// the span they live in.
    /// </summary>
    public int AddTable(int parent, TableWidget table)
    {
        ArgumentNullException.ThrowIfNull(table);
        ThrowIfNotAWidget(parent);
        if (_widgets[parent].ChildCount > 0
            && _widgets[parent].FirstChild + _widgets[parent].ChildCount != Count)
        {
            throw new InvalidOperationException(
                $"Widget {parent} already has children before widget {Count}, so its children would not be "
                + "one span. Add all of a widget's children together.");
        }

        if (Count == _widgets.Length)
        {
            Array.Resize(ref _widgets, _widgets.Length * 2);
        }

        Array.Resize(ref _tables, _tables.Length + 1);
        _tables[^1] = table;

        var widget = Count++;
        _widgets[widget] = new Widget { Parent = parent, Table = _tables.Length - 1 };
        if (_widgets[parent].ChildCount == 0)
        {
            _widgets[parent].FirstChild = widget;
        }

        _widgets[parent].ChildCount++;
        return widget;
    }

    /// <summary>Where the last layout put the widget, in logical units from the top left of the screen.</summary>
    public LaidOutRect RectangleOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _widgets[widget].Rectangle;
    }

    /// <summary>
    /// Lays the tree out in an area of this size. Every widget takes its parent's area: this tree holds
    /// tables, and a table decides where its own cells go.
    /// </summary>
    public void LayOut(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);

        _widgets[Root].Rectangle = new LaidOutRect(0, 0, width, height);
        for (var widget = Root; widget < Count; widget++)
        {
            var area = _widgets[widget].Rectangle;
            var children = _widgets[widget];
            for (var child = children.FirstChild; child < children.FirstChild + children.ChildCount; child++)
            {
                _widgets[child].Rectangle = area;
            }

            if (widget != Root)
            {
                _tables[_widgets[widget].Table].LayOut(area);
            }
        }
    }

    private void ThrowIfNotAWidget(int widget)
    {
        if (widget < 0 || widget >= Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(widget),
                widget,
                $"Widget {widget} is outside the tree's {Count} widgets.");
        }
    }

    /// <summary>
    /// One widget of the tree. A struct in the flat array, so building and walking the tree touches no
    /// reference and allocates nothing beyond the array itself.
    /// </summary>
    [StructLayout(LayoutKind.Auto)]
    private struct Widget
    {
        public int Parent;
        public int FirstChild;
        public int ChildCount;
        public int Table;
        public LaidOutRect Rectangle;
    }
}
