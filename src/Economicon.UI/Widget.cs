// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// One widget of a <see cref="WidgetTree"/>: what kind it is, what it carries, which children it holds and
/// the box the last layout gave it. The tree keeps these in one flat array, a parent before its children.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct Widget
{
    public int FirstChild;
    public int ChildCount;
    public int Kind;
    public int Payload;

    /// <summary>The widget holding this one, so a change can be marked from here up to the root.</summary>
    public int Parent;

    /// <summary>The layout in which this widget was last laid out, which is how a counter can name it.</summary>
    public int LaidOutAt;

    public WidgetLayout Layout;
    public LaidOutRect Rectangle;

    /// <summary>
    /// The clip this widget was last laid out under: what a widget lays out inside its box depends on the
    /// part of that box its clip shows, so a clip that moved is as much a reason to lay out again as a box
    /// that moved.
    /// </summary>
    public LaidOutRect LaidOutClip;

    /// <summary>This widget must be laid out again.</summary>
    public bool Changed;

    /// <summary>Something below this widget must be laid out again, so the descent walks into it.</summary>
    public bool ChangedBelow;
}
