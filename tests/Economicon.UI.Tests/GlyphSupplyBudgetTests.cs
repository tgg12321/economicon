// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The per-frame budget: however many new glyphs a frame asks for, no frame rasterizes more pixels than the
/// budget allows, and the glyphs the budget did not reach arrive over the frames after it. The budget is
/// what keeps a screen filling with text, or an atlas being filled again, from costing one long frame
/// (goal.md, *Risks*).
/// </summary>
public class GlyphSupplyBudgetTests
{
    private const int PageSize = 1024;
    private const int Padding = 1;
    private const int Size = 16;
    private const int Glyph = 34;
    private const int Fonts = 5_000;

    // Glyph 34 at 16 pixels is an 8 by 8 box, which with a pixel of padding on every side reserves 10 by 10.
    private const int PixelsAGlyph = 100;

    // Enough glyphs a frame that the fifty thousand lookups the whole test makes stay inside the fast
    // tier's second, and few enough that ten frames are needed for the five thousand glyphs.
    private const int GlyphsAFrame = 500;
    private const int Budget = GlyphsAFrame * PixelsAGlyph;

    [Test]
    public void Rasterize_FiveThousandNewGlyphsInOneFrame_StaysWithinTheBudgetAndHasThemAllAfterTheFramesItImplies()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var supply = new GlyphSupply(
            atlas, BoxFonts.Ready(log.CreateLogger("engine:text"), Fonts), Budget,
            log.CreateLogger("engine:text"));
        var frames = Fonts / GlyphsAFrame;

        for (var frame = 0; frame < frames; frame++)
        {
            supply.StartFrame();
            AskForEveryGlyph(supply);
            var rasterized = RasterizedOnAThreadOfItsOwn(supply);

            Assert.That(
                rasterized * PixelsAGlyph,
                Is.LessThanOrEqualTo(Budget),
                FormattableString.Invariant($"Frame {frame} rasterized {rasterized} glyphs."));
        }

        supply.StartFrame();
        var missing = AskForEveryGlyph(supply);

        Assert.That(missing, Is.Zero);
        Assert.That(supply.Statistics.GlyphsCached, Is.EqualTo(Fonts));
        Assert.That(supply.Statistics.Pending, Is.Zero);
    }

    [Test]
    public void Rasterize_AGlyphWiderThanTheWholeBudget_RasterizesItOnItsOwnSoNothingIsEverStuck()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var supply = new GlyphSupply(
            atlas, BoxFonts.Ready(log.CreateLogger("engine:text")), pixelBudgetPerFrame: PixelsAGlyph / 4,
            log.CreateLogger("engine:text"));

        supply.StartFrame();
        supply.TryGet(font: 0, Size, Glyph, out _);
        var rasterized = RasterizedOnAThreadOfItsOwn(supply);
        supply.StartFrame();
        var found = supply.TryGet(font: 0, Size, Glyph, out _);

        Assert.That(rasterized, Is.EqualTo(1));
        Assert.That(found, Is.True);
    }

    private static int AskForEveryGlyph(GlyphSupply supply)
    {
        var missing = 0;
        for (var font = 0; font < Fonts; font++)
        {
            if (!supply.TryGet(font, Size, Glyph, out _))
            {
                missing++;
            }
        }

        return missing;
    }

    private static int RasterizedOnAThreadOfItsOwn(GlyphSupply supply)
    {
        var rasterized = 0;
        var rasterizing = new ThreadOfItsOwn(() => rasterized = supply.Rasterize());
        rasterizing.Join();
        return rasterized;
    }
}
