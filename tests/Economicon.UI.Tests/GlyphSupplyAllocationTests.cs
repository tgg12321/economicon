// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The per-frame update runs on the frame thread for every glyph on screen, so in steady state it must
/// allocate nothing (design section 9): a collection in the middle of a frame is a hitch. That holds whether
/// the glyphs are all there or all missing - a frame that asks for glyphs nothing has rasterized yet is the
/// first frame of every screen of text. The fixture runs on its own, because an exact byte count needs a
/// worker NUnit is not running other fixtures on.
/// </summary>
[NonParallelizable]
public class GlyphSupplyAllocationTests
{
    private const int PageSize = 512;
    private const int Padding = 1;
    private const int Size = 16;
    private const int Font = 0;
    private const int FirstGlyph = 2;
    private const int Glyphs = 90;
    private const int Budget = 64 * 1024;

    // Allocation.Measure runs the code once for each warm-up run and once for each measured run.
    private const int WarmUpRuns = 4;
    private const int MeasuredRuns = 64;

    [Test]
    public void StartFrameAndTryGet_GlyphsTheAtlasHoldsAfterWarmUp_AllocateNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var supply = new GlyphSupply(
            new GlyphAtlas(PageSize, pageCount: 1, Padding),
            BoxFonts.Ready(log.CreateLogger("engine:text")),
            Budget,
            log.CreateLogger("engine:text"));
        AskUntilEveryGlyphIsThere(supply);

        var found = 0;
        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            supply.StartFrame();
            for (var glyph = FirstGlyph; glyph < FirstGlyph + Glyphs; glyph++)
            {
                if (supply.TryGet(Font, Size, glyph, out _))
                {
                    found++;
                }
            }
        });

        Assert.That(found, Is.EqualTo((WarmUpRuns + MeasuredRuns) * Glyphs), "every glyph was there");
        Assert.That(bytes, Is.Zero);
    }

    [Test]
    public void StartFrameAndTryGet_GlyphsNothingHasRasterizedYetAfterWarmUp_AllocateNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var supply = new GlyphSupply(
            new GlyphAtlas(PageSize, pageCount: 1, Padding),
            BoxFonts.Ready(log.CreateLogger("engine:text")),
            Budget,
            log.CreateLogger("engine:text"));

        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            supply.StartFrame();
            for (var glyph = FirstGlyph; glyph < FirstGlyph + Glyphs; glyph++)
            {
                supply.TryGet(Font, Size, glyph, out _);
            }
        });

        Assert.That(supply.Statistics.Pending, Is.EqualTo(Glyphs), "nothing rasterized them");
        Assert.That(bytes, Is.Zero);
    }

    private static void AskUntilEveryGlyphIsThere(GlyphSupply supply)
    {
        for (var frame = 0; frame < Glyphs + 2; frame++)
        {
            supply.StartFrame();
            var missing = 0;
            for (var glyph = FirstGlyph; glyph < FirstGlyph + Glyphs; glyph++)
            {
                if (!supply.TryGet(Font, Size, glyph, out _))
                {
                    missing++;
                }
            }

            if (missing == 0)
            {
                return;
            }

            var rasterizing = new ThreadOfItsOwn(() => supply.Rasterize());
            rasterizing.Join();
        }

        Assert.Fail("the glyphs never all arrived");
    }
}
