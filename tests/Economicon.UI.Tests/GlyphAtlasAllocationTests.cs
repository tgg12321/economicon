// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Looking a glyph up happens on the frame thread for every glyph on screen, so it must allocate nothing in
/// steady state (design section 9): a collection in the middle of a frame is a hitch. The fixture runs on its
/// own, because an exact byte count needs a worker NUnit is not running other fixtures on.
/// </summary>
[NonParallelizable]
public class GlyphAtlasAllocationTests
{
    private const int Size = 16;
    private const int Font = 0;
    private const int FirstAsciiGlyph = 1;
    private const int Glyphs = 90;

    // Allocation.Measure runs the code once for each warm-up run and once for each measured run.
    private const int WarmUpRuns = 4;
    private const int MeasuredRuns = 64;

    [Test]
    public void TryFind_CachedGlyphsLookedUpAgainAfterWarmUp_AllocatesNothing()
    {
        var atlas = new GlyphAtlas(pageSize: 512, pageCount: 1, padding: 1);
        var face = new BoxFontFace();
        for (var glyph = FirstAsciiGlyph; glyph < FirstAsciiGlyph + Glyphs; glyph++)
        {
            Assert.That(atlas.TryRasterize(Font, Size, glyph, face, out _), Is.True);
        }

        var found = 0;
        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            for (var glyph = FirstAsciiGlyph; glyph < FirstAsciiGlyph + Glyphs; glyph++)
            {
                if (atlas.TryFind(Font, Size, glyph, out _))
                {
                    found++;
                }
            }
        });

        Assert.That(bytes, Is.Zero);
        Assert.That(
            found,
            Is.EqualTo((WarmUpRuns + MeasuredRuns) * Glyphs),
            "every run found every glyph it had cached");
    }

    [Test]
    public void Statistics_ReadAgainAfterWarmUp_AllocatesNothing()
    {
        var atlas = new GlyphAtlas(pageSize: 512, pageCount: 1, padding: 1);
        atlas.TryRasterize(Font, Size, FirstAsciiGlyph + 33, new BoxFontFace(), out _);
        var pages = 0;

        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => pages += atlas.Statistics.Pages);

        Assert.That(bytes, Is.Zero);
        Assert.That(pages, Is.EqualTo(WarmUpRuns + MeasuredRuns));
    }
}
