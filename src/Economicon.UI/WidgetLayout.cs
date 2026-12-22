// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What a widget asks of the container it sits in, in logical pixels, and what it asks of its own children.
/// A width or height of zero asks for no size of its own: along the container's axis such a widget starts at
/// nothing and takes space only by growing, and across it a widget stretched to the container's content box
/// takes that instead. A maximum of zero is no maximum.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct WidgetLayout
{
    /// <summary>How wide the widget asks to be, or zero for no width of its own.</summary>
    public int Width { get; init; }

    /// <summary>How high the widget asks to be, or zero for no height of its own.</summary>
    public int Height { get; init; }

    /// <summary>The space the widget keeps between its own edges and its children.</summary>
    public Padding Padding { get; init; }

    /// <summary>How far apart the widget sets its children along its axis.</summary>
    public int Gap { get; init; }

    /// <summary>
    /// The share of the space its container has left over that this widget takes, against the shares of its
    /// siblings. Zero takes none of it.
    /// </summary>
    public int Grow { get; init; }

    /// <summary>
    /// The share of the space its container is short of that this widget gives up, against the shares of its
    /// siblings. Zero gives none of it, so a row of such children overflows rather than squeezing them.
    /// </summary>
    public int Shrink { get; init; }

    public int MinimumWidth { get; init; }

    public int MinimumHeight { get; init; }

    /// <summary>How wide the widget may grow or stretch at most; zero is no maximum.</summary>
    public int MaximumWidth { get; init; }

    /// <summary>How high the widget may grow or stretch at most; zero is no maximum.</summary>
    public int MaximumHeight { get; init; }

    /// <summary>Where this widget puts its children along its own axis.</summary>
    public MainAlignment MainAlignment { get; init; }

    /// <summary>Where this widget puts each of its children across its own axis.</summary>
    public CrossAlignment CrossAlignment { get; init; }

    /// <summary>Refuses a layout no screen can be laid out from: a size, a gap or a weight below zero.</summary>
    internal void ThrowIfNotALayout()
    {
        ThrowIfBelowZero(Width, nameof(Width));
        ThrowIfBelowZero(Height, nameof(Height));
        ThrowIfBelowZero(Gap, nameof(Gap));
        ThrowIfBelowZero(Grow, nameof(Grow));
        ThrowIfBelowZero(Shrink, nameof(Shrink));
        ThrowIfBelowZero(MinimumWidth, nameof(MinimumWidth));
        ThrowIfBelowZero(MinimumHeight, nameof(MinimumHeight));
        ThrowIfBelowZero(MaximumWidth, nameof(MaximumWidth));
        ThrowIfBelowZero(MaximumHeight, nameof(MaximumHeight));
        ThrowIfBelowZero(Padding.Left, "Padding.Left");
        ThrowIfBelowZero(Padding.Top, "Padding.Top");
        ThrowIfBelowZero(Padding.Right, "Padding.Right");
        ThrowIfBelowZero(Padding.Bottom, "Padding.Bottom");
    }

    private static void ThrowIfBelowZero(int size, string property)
    {
        if (size < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(size), size, $"A widget's {property} cannot be below zero.");
        }
    }
}
