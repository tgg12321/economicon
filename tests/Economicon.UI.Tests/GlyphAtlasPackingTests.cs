// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What the atlas's packing must hold for whatever glyphs a game asks for, and not only for the sizes
/// somebody thought of: two glyphs never share a pixel, and each one keeps its padding from its neighbours
/// and from the edge of its page. A glyph drawn over another is the bug this catches, and it would show up as
/// one letter's ink inside another on screen.
/// </summary>
public class GlyphAtlasPackingTests
{
    private const int PageSize = 256;
    private const int Padding = 1;
    private const int Font = 0;
    private const int LastGlyph = 111;

    // Enough glyphs to fill pages and reach the packer's awkward cases, few enough that comparing every pair
    // of them stays inside the fast tier's second.
    private static readonly Gen<(int Glyph, int PixelSize)[]> Wanted =
        Gen.Select(Gen.Int[0, LastGlyph], Gen.Int[4, 64]).Array[1, 120];

    [Test]
    public void TryRasterize_AnyGlyphsAtAnySizes_PlacesNoTwoOverTheSamePixel() =>
        Wanted.Sample(
            wanted =>
            {
                var placed = Placed(wanted);
                for (var i = 0; i < placed.Count; i++)
                {
                    for (var j = i + 1; j < placed.Count; j++)
                    {
                        if (placed[i].Page == placed[j].Page && Overlap(placed[i], placed[j], 0))
                        {
                            return false;
                        }
                    }
                }

                return true;
            },
            iter: 200);

    [Test]
    public void TryRasterize_AnyGlyphsAtAnySizes_LeavesThePaddingAroundEveryGlyph() =>
        Wanted.Sample(
            wanted =>
            {
                var placed = Placed(wanted);
                for (var i = 0; i < placed.Count; i++)
                {
                    // Inside the page by the padding on every side: nothing outside the page is ever written,
                    // so the padding there is clear by construction.
                    if (placed[i].X < Padding || placed[i].Y < Padding
                        || placed[i].X + placed[i].Width + Padding > PageSize
                        || placed[i].Y + placed[i].Height + Padding > PageSize)
                    {
                        return false;
                    }

                    for (var j = i + 1; j < placed.Count; j++)
                    {
                        if (placed[i].Page == placed[j].Page && Overlap(placed[i], placed[j], Padding))
                        {
                            return false;
                        }
                    }
                }

                return true;
            },
            iter: 200);

    /// <summary>
    /// Where the atlas put each glyph it had room for, once each: a glyph asked for twice comes back at the
    /// one rectangle it was cached at, and a glyph with nothing to draw takes no room and has no rectangle to
    /// keep anything away from.
    /// </summary>
    private static List<AtlasGlyph> Placed((int Glyph, int PixelSize)[] wanted)
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 4, Padding);
        var face = new BoxFontFace();
        var placed = new HashSet<AtlasGlyph>();
        foreach (var (glyph, pixelSize) in wanted)
        {
            if (atlas.TryRasterize(Font, pixelSize, glyph, face, out var where) && where.Width > 0)
            {
                placed.Add(where);
            }
        }

        return [.. placed];
    }

    /// <summary>Whether the two rectangles share a pixel once each is grown by <paramref name="grown"/>.</summary>
    private static bool Overlap(AtlasGlyph first, AtlasGlyph second, int grown) =>
        first.X - grown < second.X + second.Width + grown
        && second.X - grown < first.X + first.Width + grown
        && first.Y - grown < second.Y + second.Height + grown
        && second.Y - grown < first.Y + first.Height + grown;
}
