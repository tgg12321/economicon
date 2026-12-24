// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

// Between the logical units a screen is laid out in and the pixels of the target it was last laid out for.
public sealed partial class WidgetTree
{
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
    /// The scale the screen was last laid out for. A kind that places its own layers in the pixels of the
    /// target, as a chart does to keep its reduction at two points a pixel column, needs the scale itself and
    /// not only <see cref="PixelsOf"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The screen has not been laid out yet.</exception>
    internal UiScale ScaleOfTheLastLayout
    {
        get
        {
            ThrowIfThereAreNoPixelsYet();
            return _scale;
        }
    }

    /// <summary>
    /// How far along a point this many pixels from a widget's own edge stands, in the logical units the
    /// screen is laid out in: how a widget that answers where inside its own content the pointer landed -
    /// the caret of a text field - reads a pointer's pixels.
    /// </summary>
    public int LogicalAt(int pixels)
    {
        ThrowIfThereAreNoPixelsYet();
        return _scale.LogicalAt(pixels);
    }
}
