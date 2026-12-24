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

    public LaidOutRect Rectangle;
    public LaidOutRect PixelRectangle;
    public bool Shown;
    public bool Disabled;
    public bool Focused;
}
