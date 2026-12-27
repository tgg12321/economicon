// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// One widget of a <see cref="ScreenCopy"/>: everything about it that an agent reads, with its three runs of
/// text held as a start and a length in the copy's one character buffer rather than as strings of their own,
/// so that taking the same screen again writes over what is there and allocates nothing.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct CopiedWidget
{
    public int IdAt;
    public int IdLength;
    public int KindAt;
    public int KindLength;
    public int TextAt;
    public int TextLength;

    /// <summary>The widget holding this one, or <see cref="WidgetTree.NoWidget"/> for the root.</summary>
    public int Parent;

    /// <summary>
    /// The first of this widget's children in the screen's own widget order, which may be outside the page
    /// this copy holds, or <see cref="WidgetTree.NoWidget"/> when it has none.
    /// </summary>
    public int FirstChild;

    public int ChildCount;

    /// <summary>Where this widget's run of reported state fields begins, and how many it holds.</summary>
    public int FieldAt;

    public int FieldCount;

    /// <summary>Where this widget's run of copied rows begins, and how many of them it holds.</summary>
    public int RowAt;

    public int RowsHeld;

    /// <summary>Where this widget's run of copied cells begins: one row's worth of columns per row held.</summary>
    public int CellAt;

    /// <summary>How many rows the widget shows in all, and which of them its run starts at.</summary>
    public int RowTotal;

    public int FirstRow;

    /// <summary>How many columns each of its rows holds, which is none for a widget that has no rows.</summary>
    public int ColumnCount;

    /// <summary>Whether this widget's kind holds rows at all, which a widget of no rows tells apart from one whose source is empty.</summary>
    public bool HasRows;

    /// <summary>
    /// Whether the rows this copy holds of it are the ones its last layout laid out and drew. Only those were
    /// measured against their columns, so only they can say whether a cell holds its whole text.
    /// </summary>
    public bool RowsAreTheOnesDrawn;

    public LaidOutRect Rectangle;
    public LaidOutRect PixelRectangle;
    public bool Shown;
    public bool Disabled;
    public bool Focused;
}
