// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Filling the atlas again when it has no room left: it is emptied and the glyphs the frames still ask for
/// are rasterized back into it through the same per-frame budget, so a refill never costs one long frame.
/// A glyph on screen is gone from the atlas for the frames its pixels take to come back and is counted
/// pending meanwhile; what the frame thread is never given is a place a refill has taken away.
/// </summary>
public class GlyphSupplyRefillTests
{
    private const int PageSize = 64;
    private const int Padding = 1;
    private const int Size = 16;
    private const int Glyph = 34;

    // Glyph 34 at 16 pixels reserves 10 by 10 on the page, so 36 of them fill a 64-pixel page.
    private const int PageHolds = 36;
    private const int Budget = 64 * 1024;
    private const int WorkingSet = 5;

    [Test]
    public void Rasterize_AnAtlasWithNoRoomForANewGlyph_EmptiesItAndCountsWhatItThrewOut()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var face = new BoxFontFace();
        var supply = new GlyphSupply(
            atlas,
            BoxFonts.Ready(log.CreateLogger("engine:text"), PageHolds + 1, face),
            Budget,
            log.CreateLogger("engine:text"));
        FillTheAtlas(supply);

        Assert.That(supply.Statistics.GlyphsCached, Is.EqualTo(PageHolds));
        Assert.That(supply.Statistics.Refills, Is.Zero);

        // One glyph more than the page holds: the atlas has to be filled again to make room for it.
        Frame(supply, fonts: PageHolds + 1);

        Assert.That(supply.Statistics.Refills, Is.EqualTo(1));
        Assert.That(supply.Statistics.Evicted, Is.EqualTo(PageHolds));
    }

    [Test]
    public void TryGet_TheFrameAfterARefill_NeverAnswersWithAPlaceTheRefillTookAway()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var face = new BoxFontFace();
        var supply = new GlyphSupply(
            atlas,
            BoxFonts.Ready(log.CreateLogger("engine:text"), PageHolds + 1, face),
            Budget,
            log.CreateLogger("engine:text"));
        FillTheAtlas(supply);
        Frame(supply, fonts: PageHolds + 1);

        supply.StartFrame();
        var found = supply.TryGet(font: 0, Size, Glyph, out var placed);

        Assert.That(found, Is.False);
        Assert.That(placed, Is.EqualTo(default(AtlasGlyph)));
        Assert.That(supply.Statistics.Pending, Is.EqualTo(1));
    }

    [Test]
    public void Rasterize_TheFramesAfterARefill_HaveEveryGlyphStillAskedForBackAgain()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var face = new BoxFontFace();
        var supply = new GlyphSupply(
            atlas,
            BoxFonts.Ready(log.CreateLogger("engine:text"), PageHolds + 1, face),
            Budget,
            log.CreateLogger("engine:text"));
        FillTheAtlas(supply);
        Frame(supply, fonts: PageHolds + 1);

        // The glyphs on screen from here on: the frames after the refill ask for these alone, so these are
        // the ones the atlas is filled with again.
        AskUntilEveryGlyphIsThere(supply, WorkingSet);

        supply.StartFrame();
        for (var font = 0; font < WorkingSet; font++)
        {
            Assert.That(supply.TryGet(font, Size, Glyph, out _), Is.True, $"font {font} came back");
        }

        // The working set and the one new glyph the refill was for: nothing the frames stopped asking for.
        Assert.That(supply.Statistics.GlyphsCached, Is.EqualTo(WorkingSet + 1));
        Assert.That(supply.Statistics.Refills, Is.EqualTo(1));
    }

    [Test]
    public void Rasterize_AfterARefill_HoldsEveryGlyphsOwnPixelsAndNoTwoOverTheSamePlace()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var face = new BoxFontFace();
        var supply = new GlyphSupply(
            atlas,
            BoxFonts.Ready(log.CreateLogger("engine:text"), PageHolds + 1, face),
            Budget,
            log.CreateLogger("engine:text"));
        FillTheAtlas(supply);
        Frame(supply, fonts: PageHolds + 1);
        AskUntilEveryGlyphIsThere(supply, WorkingSet);

        supply.StartFrame();
        var places = new List<AtlasGlyph>();
        for (var font = 0; font < WorkingSet; font++)
        {
            supply.TryGet(font, Size, Glyph, out var placed);
            places.Add(placed);
        }

        var page = WrittenOnAThreadOfItsOwn(atlas);
        foreach (var placed in places)
        {
            AssertHoldsGlyph(page, placed, face);
        }

        for (var first = 0; first < places.Count; first++)
        {
            for (var second = first + 1; second < places.Count; second++)
            {
                Assert.That(
                    Overlap(places[first], places[second]),
                    Is.False,
                    $"{places[first]} and {places[second]} are apart");
            }
        }
    }

    [Test]
    public void Rasterize_ARefill_LeavesALineWithTheFrameItHappenedIn()
    {
        using var written = new MemoryStream();
        using var log = new JsonLinesLog(written, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var face = new BoxFontFace();
        var supply = new GlyphSupply(
            atlas,
            BoxFonts.Ready(log.CreateLogger("engine:text"), PageHolds + 1, face),
            Budget,
            log.CreateLogger("engine:text"));
        FillTheAtlas(supply);
        Frame(supply, fonts: PageHolds + 1);
        log.Flush();

        var line = LoggedLines.Of(written).Single(line => line.Contains("Refilled the glyph atlas", StringComparison.Ordinal));

        // Two frames filled the page - one to rasterize its glyphs and one to find them all there - so the
        // frame that asks for one glyph more than it holds is the third.
        Assert.That(line, Does.Contain("at frame 3"));
        Assert.That(line, Does.Contain(FormattableString.Invariant($"{PageHolds} glyphs thrown out")));
    }

    // A caller refills a page that still has room when what its glyphs are rasterized from has changed under
    // it - another face registered for the same font, a different size of the same text - and the benchmark
    // that measures a refill inside its own measured frames asks for one the same way
    // (work/m4-frame-bench/goal.md, "Loading and refill remain inside the measured proof"). The frame thread
    // asks; the atlas is emptied on the rasterizing thread's next pass and not before.
    [Test]
    public void RefillOnTheNextPass_AnAtlasWithRoomToSpare_EmptiesItOnTheNextPassAndFillsItAgain()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var face = new BoxFontFace();
        var supply = new GlyphSupply(
            atlas, BoxFonts.Ready(log.CreateLogger("engine:text"), WorkingSet, face), Budget,
            log.CreateLogger("engine:text"));
        AskUntilEveryGlyphIsThere(supply, WorkingSet);

        supply.RefillOnTheNextPass();

        // Asked for, and nothing emptied until the rasterizing thread runs again.
        Assert.That(supply.Statistics.Refills, Is.Zero);
        Assert.That(supply.Statistics.GlyphsCached, Is.EqualTo(WorkingSet));

        var missing = Frame(supply, WorkingSet);

        Assert.That(supply.Statistics.Refills, Is.EqualTo(1));
        Assert.That(supply.Statistics.Evicted, Is.EqualTo(WorkingSet));
        Assert.That(missing, Is.Zero, "the frame that asks for the refill still draws from the old places");
        AskUntilEveryGlyphIsThere(supply, WorkingSet);
        Assert.That(supply.Statistics.Refills, Is.EqualTo(1), "one ask empties the atlas once");
        Assert.That(supply.Statistics.GlyphsCached, Is.EqualTo(WorkingSet));
    }

    [Test]
    public void RefillOnTheNextPass_AnAtlasWithNothingInIt_LeavesTheRefillCountAlone()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var supply = new GlyphSupply(
            atlas, BoxFonts.Ready(log.CreateLogger("engine:text"), WorkingSet, new BoxFontFace()), Budget,
            log.CreateLogger("engine:text"));

        supply.RefillOnTheNextPass();
        Frame(supply, WorkingSet);

        Assert.That(supply.Statistics.Refills, Is.Zero);
    }

    private static void FillTheAtlas(GlyphSupply supply)
    {
        AskUntilEveryGlyphIsThere(supply, PageHolds);
        Assert.That(supply.Statistics.Refills, Is.Zero, "the page holds this many without being refilled");
    }

    private static void AskUntilEveryGlyphIsThere(GlyphSupply supply, int fonts)
    {
        for (var frame = 0; frame < fonts + 2; frame++)
        {
            if (Frame(supply, fonts) == 0)
            {
                return;
            }
        }

        Assert.Fail(FormattableString.Invariant($"{fonts} glyphs never all arrived."));
    }

    /// <summary>One frame: ask for every glyph, rasterize what the budget allows, and answer what is missing.</summary>
    private static int Frame(GlyphSupply supply, int fonts)
    {
        supply.StartFrame();
        var missing = 0;
        for (var font = 0; font < fonts; font++)
        {
            if (!supply.TryGet(font, Size, Glyph, out _))
            {
                missing++;
            }
        }

        var rasterizing = new ThreadOfItsOwn(() => supply.Rasterize());
        rasterizing.Join();
        return missing;
    }

    private static bool Overlap(AtlasGlyph first, AtlasGlyph second) =>
        first.Page == second.Page
        && first.X - Padding < second.X + second.Width + Padding
        && second.X - Padding < first.X + first.Width + Padding
        && first.Y - Padding < second.Y + second.Height + Padding
        && second.Y - Padding < first.Y + first.Height + Padding;

    private static PngFile WrittenOnAThreadOfItsOwn(GlyphAtlas atlas)
    {
        using var stream = new MemoryStream();
        var writing = new ThreadOfItsOwn(() => atlas.WritePage(0, stream));
        writing.Join();
        return PngFile.Read(stream.ToArray());
    }

    private static void AssertHoldsGlyph(PngFile page, AtlasGlyph placed, BoxFontFace face)
    {
        var coverage = new byte[placed.Width * placed.Height];
        face.Rasterize(Glyph, Size, coverage, placed.Width);

        var written = new byte[coverage.Length];
        for (var y = 0; y < placed.Height; y++)
        {
            for (var x = 0; x < placed.Width; x++)
            {
                var pixel = (((placed.Y + y) * page.Width) + placed.X + x) * 3;
                written[(y * placed.Width) + x] = page.Pixels[pixel];
            }
        }

        Assert.That(written, Is.EqualTo(coverage));
        Assert.That(coverage, Has.Some.GreaterThan(0), "the glyph has ink to find");
    }
}
