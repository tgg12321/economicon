// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The state of one widget of the <c>engine:tooltip</c> kind: the note it shows, the widget it belongs to,
/// and where the last layout put it. A tooltip is open while the pointer has rested on that widget for the
/// delay its own style gives, and it closes the moment the pointer leaves it; nothing else opens or
/// closes it, so a frame of the pointer is all it is told.
/// </summary>
/// <remarks>
/// A tooltip floats over the screen rather than sitting in the flow of the container that holds it: it works
/// out its own box from the widget it belongs to and from the screen, and asks its container for no size at
/// all. Its widest line and the space around its text are the widget's own and not a look, because a layout
/// runs before any size of a frame's looks reaches a widget.
/// </remarks>
public sealed class TooltipWidget
{
    private LaidOutRect _laidOutAtOwner;
    private LaidOutRect _laidOutAtScreen;

    /// <summary>A note of this text, wrapped at this width, with this much space around it.</summary>
    /// <param name="text">What the tooltip says.</param>
    /// <param name="face">The face it is laid out in.</param>
    /// <param name="pixelSize">The pixel size it is laid out at.</param>
    /// <param name="widestLine">How wide the text may get before it wraps, in logical units.</param>
    /// <param name="padding">The space between the text and the edges of the tooltip, in logical units.</param>
    public TooltipWidget(string text, IFontFace face, int pixelSize, int widestLine, Padding padding)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widestLine);
        ArgumentOutOfRangeException.ThrowIfNegative(padding.Left, nameof(padding));
        ArgumentOutOfRangeException.ThrowIfNegative(padding.Top, nameof(padding));
        ArgumentOutOfRangeException.ThrowIfNegative(padding.Right, nameof(padding));
        ArgumentOutOfRangeException.ThrowIfNegative(padding.Bottom, nameof(padding));
        Text = new TextWidget(text, face, pixelSize);
        WidestLine = widestLine;
        Padding = padding;
    }

    /// <summary>What the tooltip says. Giving it other text has the next layout lay that text out.</summary>
    public TextWidget Text { get; }

    /// <summary>How wide the text may get before it wraps, in logical units.</summary>
    public int WidestLine { get; }

    /// <summary>The space between the text and the edges of the tooltip, in logical units.</summary>
    public Padding Padding { get; }

    /// <summary>
    /// The widget this tooltip belongs to: it opens while the pointer rests on that one. A handle and not an
    /// index, so a tooltip held across a rebuild of the screen does not come back belonging to whichever
    /// widget took the index. A tooltip that belongs to no widget never opens.
    /// </summary>
    public WidgetHandle Owner { get; set; }

    /// <summary>
    /// Where the last layout put the tooltip, wholly inside the screen, whether or not it is open. It sits
    /// under the widget it belongs to, lined up with that widget's left edge, and above it instead where the
    /// screen has no room below; either way it is pushed back inside the screen's edges rather than hung over
    /// them.
    /// </summary>
    public LaidOutRect Box { get; private set; }

    /// <summary>
    /// Whether the tooltip is open: the pointer is over the widget it belongs to and has rested there for
    /// <paramref name="delayInMilliseconds"/>, which is what the tooltip's own style sets. A widget that is
    /// gone, or a pointer that has left the screen, leaves it closed.
    /// </summary>
    public bool IsOpen(WidgetTree tree, int delayInMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var owner = tree.WidgetOf(Owner);
        return owner != WidgetTree.NoWidget
            && tree.IsHovered(owner)
            && tree.MillisecondsHovered >= delayInMilliseconds;
    }

    /// <summary>
    /// Whether the text, the widget the tooltip belongs to or the screen has moved since the last layout. The
    /// box is worked out from the last two, so a tooltip nothing moved around keeps the one it has.
    /// </summary>
    internal bool MustLayOutAgain(WidgetTree tree) =>
        Text.Stale
        || OwnerBoxIn(tree) != _laidOutAtOwner
        || tree.RectangleOf(WidgetTree.Root) != _laidOutAtScreen;

    internal LaidOutRect OwnerBoxIn(WidgetTree tree)
    {
        var owner = tree.WidgetOf(Owner);
        return owner == WidgetTree.NoWidget ? default : tree.RectangleOf(owner);
    }

    /// <summary>
    /// Works out where the tooltip goes: under the widget it belongs to where the screen has room, above it
    /// where it has not, and moved back inside the screen on either axis rather than over its edge. A tooltip
    /// at any corner of the screen is therefore wholly inside it.
    /// </summary>
    internal void LayOut(LaidOutRect screen, LaidOutRect owner)
    {
        Text.LayOut(WidestLine);
        var width = Text.LaidOut.Width + Padding.Left + Padding.Right;
        var height = Text.LaidOut.Height + Padding.Top + Padding.Bottom;
        var under = owner.Y + owner.Height;
        var y = under + height <= screen.Y + screen.Height ? under : owner.Y - height;
        Box = new LaidOutRect(
            Inside(owner.X, width, screen.X, screen.Width),
            Inside(y, height, screen.Y, screen.Height),
            width,
            height);
        _laidOutAtOwner = owner;
        _laidOutAtScreen = screen;
    }

    /// <summary>Where the text itself goes, which is the box inside the space around it.</summary>
    internal LaidOutRect TextBox() =>
        new(
            Box.X + Padding.Left,
            Box.Y + Padding.Top,
            Math.Max(0, Box.Width - Padding.Left - Padding.Right),
            Math.Max(0, Box.Height - Padding.Top - Padding.Bottom));

    // A tooltip wider or higher than the screen starts at the screen's own edge: it is cut off at the far
    // edge rather than at the near one, where the first words would be the ones lost.
    private static int Inside(int at, int size, int edge, int room) =>
        Math.Clamp(at, edge, Math.Max(edge, edge + room - size));
}
