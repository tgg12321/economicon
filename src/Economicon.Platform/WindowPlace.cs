// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Platform;

/// <summary>
/// Where a window sits and how big it is, in the one coordinate space the system lays its displays out in:
/// what a window reports, what a previous run saved, and what <see cref="Display.Bounds"/> covers.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct WindowPlace
{
    /// <summary>Describes a place by its corner and its size.</summary>
    /// <param name="left">The left edge, which is negative on a display to the left of the first one.</param>
    /// <param name="top">The top edge.</param>
    /// <param name="width">The width in logical units; more than zero.</param>
    /// <param name="height">The height in logical units; more than zero.</param>
    public WindowPlace(int left, int top, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Left = left;
        Top = top;
        Width = width;
        Height = height;
    }

    /// <summary>The left edge, which is negative on a display to the left of the first one.</summary>
    public int Left { get; }

    /// <summary>The top edge.</summary>
    public int Top { get; }

    /// <summary>The width in logical units.</summary>
    public int Width { get; }

    /// <summary>The height in logical units.</summary>
    public int Height { get; }

    /// <summary>
    /// Whether the window's own corner - where its bar is, and so the one place a person can take hold of it -
    /// falls on one of these displays. A place saved on a machine with another display, or on a display since
    /// unplugged, falls on none of them and must not be used.
    /// </summary>
    /// <param name="displays">The displays the system lists now.</param>
    public bool IsOn(IReadOnlyList<Display> displays)
    {
        ArgumentNullException.ThrowIfNull(displays);

        for (var i = 0; i < displays.Count; i++)
        {
            var bounds = displays[i].Bounds;
            if (Left >= bounds.Left
                && Left < bounds.Left + bounds.Width
                && Top >= bounds.Top
                && Top < bounds.Top + bounds.Height)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// This place where it <see cref="IsOn"/> one of these displays, and otherwise a place of the same size -
    /// cut down to what the display holds - in the middle of the first display given, which is the one the
    /// system lists first.
    /// </summary>
    /// <param name="displays">The displays the system lists now; at least one.</param>
    /// <exception cref="ArgumentException">The list is empty: there is nowhere to put a window.</exception>
    public WindowPlace MovedOnto(IReadOnlyList<Display> displays)
    {
        ArgumentNullException.ThrowIfNull(displays);

        if (displays.Count == 0)
        {
            throw new ArgumentException("A window needs a display to open on, and none was listed.", nameof(displays));
        }

        if (IsOn(displays))
        {
            return this;
        }

        var first = displays[0];

        return InTheMiddleOf(
            first,
            Math.Min(Width, first.Bounds.Width),
            Math.Min(Height, first.Bounds.Height));
    }

    /// <summary>A place of this size in the middle of a display, which is where a window with no place goes.</summary>
    /// <param name="display">The display to put it on.</param>
    /// <param name="width">The width in logical units; more than zero.</param>
    /// <param name="height">The height in logical units; more than zero.</param>
    /// <exception cref="ArgumentException">The display has no size, so it is none the system listed.</exception>
    public static WindowPlace InTheMiddleOf(Display display, int width, int height)
    {
        var bounds = display.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            throw new ArgumentException(
                "A window can only be put in the middle of a display the system listed, and this one has no size.",
                nameof(display));
        }

        return new WindowPlace(
            bounds.Left + ((bounds.Width - width) / 2),
            bounds.Top + ((bounds.Height - height) / 2),
            width,
            height);
    }
}
