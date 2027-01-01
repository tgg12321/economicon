// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// Which halvings of the picture one view's bloom is blurred through: level 0 is half the picture's size, and a
/// view keeps its own rectangle of every level.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct BloomLevels(int First, int Count, float LastShare)
{
    // The blur of a level reaches about this many of its own texels.
    private const float TexelsReached = 2;

    internal static int Shrink(int level) => 2 << level;

    internal static int MostIn(int width, int height) => Math.Max(1, BitOperations.Log2((uint)Math.Min(width, height)));

    internal static BloomLevels Of(in BrightScene look, in TexelRect view)
    {
        var first = look.CoarseBloom ? 1 : 0;
        var most = Math.Max(1, MostIn(view.Width, view.Height) - first);
        first = Math.Min(first, MostIn(view.Width, view.Height) - 1);
        var octaves = 1 + MathF.Log2(look.BloomWidth * view.Height / (Shrink(first) * TexelsReached));
        octaves = Math.Clamp(octaves, 1, most);
        var count = (int)MathF.Ceiling(octaves);
        return new BloomLevels(first, count, octaves - (count - 1));
    }

    internal int End => First + Count;

    /// <summary>False for a view one pixel across that falls between the texels of its finest level.</summary>
    internal bool Hold(in TexelRect view) => AreaOf(view, First) is { Width: > 0, Height: > 0 };

    /// <summary>How much of a level's finished blur comes from the coarser levels below it.</summary>
    internal float CoarserShare(int level)
    {
        var coarser = End - level - 2 + LastShare;
        return coarser / (coarser + 1);
    }

    /// <summary>Views that do not overlap in the picture do not share a texel of any level either.</summary>
    internal static TexelRect AreaOf(in TexelRect view, int level)
    {
        var (left, top) = (Edge(view.Left, level), Edge(view.Top, level));
        return new TexelRect(
            left, top, Edge(view.Left + view.Width, level) - left, Edge(view.Top + view.Height, level) - top);
    }

    private static int Edge(int pixel, int level) => (pixel + Shrink(level) - 1) / Shrink(level);
}
