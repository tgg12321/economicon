// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// A laid-out area in logical units, measured from the top left of the screen. A rectangle may reach outside
/// the area it was laid out in: a row scrolled half out of view keeps its whole height, and whoever draws it
/// clips.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct LaidOutRect(int X, int Y, int Width, int Height)
{
    /// <summary>
    /// Whether this rectangle holds the unit at x and y. A rectangle is half open: the units on its left and
    /// top edges are inside it, those on its right and bottom edges belong to whatever sits beyond them. So a
    /// point on an edge two widgets share is claimed by exactly one of them.
    /// </summary>
    public bool Contains(int x, int y) =>
        x >= X && x < X + Width && y >= Y && y < Y + Height;

    /// <summary>
    /// Whether the two rectangles share at least one unit. Two that only touch along an edge do not, by the
    /// half-open rule of <see cref="Contains(int, int)" />, and neither does one of no width or height.
    /// </summary>
    public bool Overlaps(LaidOutRect other) =>
        Width > 0 && Height > 0 && other.Width > 0 && other.Height > 0
        && X < other.X + other.Width && other.X < X + Width
        && Y < other.Y + other.Height && other.Y < Y + Height;

    /// <summary>
    /// The units both rectangles hold, which is how a clip inside another clip is worked out. Rectangles that
    /// do not meet intersect to no size, which holds nothing and overlaps nothing.
    /// </summary>
    public LaidOutRect IntersectedWith(LaidOutRect other)
    {
        var left = Math.Max(X, other.X);
        var top = Math.Max(Y, other.Y);
        var right = Math.Min(X + Width, other.X + other.Width);
        var bottom = Math.Min(Y + Height, other.Y + other.Height);
        return new LaidOutRect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }
}
