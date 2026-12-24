// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The widget kind the mod registers to draw a line of its own (design principle 3): it paints a
/// <see cref="WarmthSpark"/>'s backing and writes the floor's warmth across it as one line in the draw list.
/// The engine's own chart kinds go through the same registry and the same line primitive, so a picture the
/// engine can draw but a mod cannot does not exist.
/// </summary>
public sealed class WarmthSparkType : WidgetType
{
    /// <summary>A kind of the mod's own, under the mod's own namespace.</summary>
    public WarmthSparkType()
        : base(Kind)
    {
    }

    /// <summary>The ID the mod's line kind is registered under.</summary>
    public static NamespacedId Kind => new("testmod:warmth-spark");

    /// <summary>A spark holds no text, so a layout of it lays no glyph run out.</summary>
    protected override int LayOut(WidgetTree tree, int widget, LaidOutRect clip) => 0;

    /// <summary>
    /// Writes the spark: its backing over the whole widget and its line over that, in the pixels of the
    /// widget's own rectangle. The clip is the one the tree set, so the line is cut to the area the widget
    /// was given exactly as an engine chart's lines are.
    /// </summary>
    protected override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list, WidgetLooks looks)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(list);

        var spark = tree.StateOf<WarmthSpark>(widget);
        ThrowIfThereIsNoRoom(list, spark.HasALine ? spark.Held : 0);

        list.AddQuad(tree.RectangleOf(widget), WarmthSpark.Backing);
        if (spark.HasALine)
        {
            list.AddPolyline(spark.PointsIn(tree.PixelRectangleOf(widget)), spark.Width, WarmthSpark.Line);
        }
    }

    /// <summary>A spark is a picture of the floor and answers nothing, so the pointer passes through it.</summary>
    protected override bool TakesPointer(WidgetTree tree, int widget) => false;

    /// <summary>
    /// Refuses a draw list too small for the spark, naming what is left and what the spark needs. The
    /// engine's add methods do not check, so every kind checks for itself (UiDrawList.AddQuad).
    /// </summary>
    private static void ThrowIfThereIsNoRoom(UiDrawList list, int points)
    {
        if (list.RoomForQuads >= 1
            && (points == 0 || (list.RoomForPolylines >= 1 && list.RoomForLinePoints >= points)))
        {
            return;
        }

        throw new InvalidOperationException(
            string.Format(
                CultureInfo.InvariantCulture,
                "The draw list has room for {0} quads, {1} lines and {2} line points, and this warmth spark "
                + "needs 1 quad, 1 line and {3} line points.",
                list.RoomForQuads,
                list.RoomForPolylines,
                list.RoomForLinePoints,
                points));
    }
}
