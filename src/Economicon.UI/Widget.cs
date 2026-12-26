// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// One widget of a <see cref="WidgetTree"/>: what kind it is, which children it holds and
/// the box the last layout gave it. The tree keeps these in one flat array, a parent before its children.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct Widget
{
    public int FirstChild;
    public int ChildCount;
    public int Kind;

    /// <summary>
    /// The number of the style this widget is drawn from, in the theme its tree carries: resolved from its
    /// kind and its style class when the widget is added and again when the theme changes, never per frame.
    /// </summary>
    public int Style;

    /// <summary>
    /// The style class the screen gave this widget, or nothing for the plain style of its kind. Kept so a
    /// new theme can resolve the widget's style again without the screen being built afresh.
    /// </summary>
    public string? StyleClass;

    /// <summary>
    /// The number this tree gave the widget, counted up once per widget and never given out twice, so a hold
    /// on a widget taken before a rebuild does not come back as whichever widget took its index.
    /// </summary>
    public int Serial;

    /// <summary>How far a scroll container has moved its children up, in logical units. Nothing else uses it.</summary>
    public int ScrollOffset;

    /// <summary>
    /// How far the last layout found this scroll container's children could be moved up: 0 when they fit
    /// inside it. The wheel needs it to tell a container that can still scroll from one at its end.
    /// </summary>
    public int ScrollLimit;

    /// <summary>The widget holding this one, so a change can be marked from here up to the root.</summary>
    public int Parent;

    /// <summary>
    /// Which one of this widget's children the screen shows, or <see cref="WidgetTree.EveryChild"/> for all
    /// of them, which every container answers. The layout asks the kind and leaves the answer here, so the
    /// draw and a hit test read a number instead of asking again.
    /// </summary>
    public int ShownChild;

    /// <summary>The layout in which this widget was last laid out, which is how a counter can name it.</summary>
    public int LaidOutAt;

    /// <summary>
    /// The layout the screen asked for, kept apart from <see cref="Layout"/> because a container's style
    /// fills in what that layout leaves at nothing: a theme that changes has to lay the asked layout under
    /// the new theme, not under what the last theme made of it.
    /// </summary>
    public WidgetLayout Asked;

    /// <summary>What the widget is laid out by: the layout it asked for with its style filled into it.</summary>
    public WidgetLayout Layout;
    public LaidOutRect Rectangle;

    /// <summary>
    /// The clip this widget was last laid out under: what a widget lays out inside its box depends on the
    /// part of that box its clip shows, so a clip that moved is as much a reason to lay out again as a box
    /// that moved.
    /// </summary>
    public LaidOutRect LaidOutClip;

    /// <summary>
    /// Whether the reading a layout file named under <see cref="WidgetDef.ShownWhile"/> is false, so the
    /// screen is not showing this widget: it is given no space by the container it sits in, laid out,
    /// drawn and hit-tested as the children of an unchosen tab are, which is not at all. False for a widget
    /// no file wrote that field on, which is every widget unless a pack says otherwise.
    /// </summary>
    public bool HiddenByItsReading;

    /// <summary>This widget must be laid out again.</summary>
    public bool Changed;

    /// <summary>Something below this widget must be laid out again, so the descent walks into it.</summary>
    public bool ChangedBelow;
}
