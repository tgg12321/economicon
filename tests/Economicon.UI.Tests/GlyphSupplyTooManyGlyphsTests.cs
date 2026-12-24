// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What one frame asks for can be more than the whole atlas can hold, however it is packed, and more than one
/// frame is allowed to ask for at all. That is nobody's exception to catch in a frame: the frame draws the
/// glyphs that are there, and the atlas leaves an error an agent can read, naming what was asked for and how
/// big the atlas is (goal.md, *Visibility*).
/// </summary>
public class GlyphSupplyTooManyGlyphsTests
{
    private const int Padding = 1;
    private const int Size = 16;
    private const int Glyph = 34;
    private const int Budget = 64 * 1024;

    // BoxFontFace's space, which measures nothing however large it is asked for, at sizes the atlas keeps
    // apart (PixelSizeFor rounds none of these onto another).
    private const int Space = 1;
    private static readonly int[] SpaceSizes = [16, 17, 18];

    // A 32-pixel page holds nine of glyph 34's 10 by 10 reservations, and the frame asks for far more.
    private const int PageSize = 32;
    private const int PageHolds = 9;
    private const int Asked = 30;

    private const string AnErrorLine = "\"level\":\"error\"";

    // GlyphSupply's own limit on the glyphs one frame may ask for, mirrored here because it is private: the
    // handover rings and the set of what this frame has asked for are all made at it and none of them grows.
    private const int MostAskedPerFrame = 1024;

    // Glyphs enough that one frame runs past that limit with room to spare.
    private const int MoreThanAFrameMayAskFor = MostAskedPerFrame + 200;

    [Test]
    public void Rasterize_MoreGlyphsInOneFrameThanTheAtlasCanHold_LeavesOneErrorNamingTheCountsAndTheAtlasSize()
    {
        using var written = new MemoryStream();
        using var log = new JsonLinesLog(written, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var supply = SupplyOf(atlas, log, BoxFonts.Ready(log.CreateLogger("engine:text"), Asked));

        supply.StartFrame();
        AskForEveryGlyph(supply);
        RasterizeOnAThreadOfItsOwn(supply);
        log.Flush();

        var errors = ErrorsIn(written);
        Assert.That(errors, Has.Length.EqualTo(1), "one line for the frame, not one for every glyph left over");
        Assert.That(errors[0], Does.Contain(FormattableString.Invariant($"asks for {Asked} glyphs")));
        Assert.That(errors[0], Does.Contain(FormattableString.Invariant($"1 pages of {PageSize} pixels square")));
        Assert.That(errors[0], Does.Contain(FormattableString.Invariant($"glyph {Glyph} at {Size} pixels")));
    }

    [Test]
    public void Rasterize_MoreGlyphsInOneFrameThanTheAtlasCanHold_PlacesWhatFitsAndLeavesTheRestPending()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var supply = SupplyOf(atlas, log, BoxFonts.Ready(log.CreateLogger("engine:text"), Asked));

        supply.StartFrame();
        AskForEveryGlyph(supply);
        RasterizeOnAThreadOfItsOwn(supply);
        supply.StartFrame();
        var missing = AskForEveryGlyph(supply);

        // The page was filled, emptied once to make room, and filled again: what the frame can draw is a
        // page's worth, and the glyphs it cannot draw are the ones it asks for again.
        Assert.That(Asked - missing, Is.EqualTo(PageHolds));
        Assert.That(supply.Statistics.Pending, Is.EqualTo(Asked - PageHolds));
        Assert.That(supply.Statistics.Refills, Is.EqualTo(1));
    }

    [Test]
    public void Rasterize_AGlyphBiggerThanAWholePage_ReportsItWithoutEmptyingTheAtlas()
    {
        using var written = new MemoryStream();
        using var log = new JsonLinesLog(written, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(pageSize: 16, pageCount: 1, Padding);
        var supply = SupplyOf(atlas, log, BoxFonts.Ready(log.CreateLogger("engine:text")));

        supply.StartFrame();
        supply.TryGet(font: 0, pixelSize: 48, Glyph, out _);
        RasterizeOnAThreadOfItsOwn(supply);
        log.Flush();

        Assert.That(ErrorsIn(written), Has.Length.EqualTo(1));
        Assert.That(supply.Statistics.Refills, Is.Zero, "an atlas with nothing in it has no room to make");
    }

    [Test]
    public void Rasterize_AFaceThatCannotRasterize_LeavesItsExceptionOnTheRasterizingThreadAndTheFrameGoesOn()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(pageSize: 64, pageCount: 1, Padding);
        var fonts = BoxFonts.Ready(
            log.CreateLogger("engine:text"), new FontFiles(), new ThrowingFontFace(), new BoxFontFace());
        var supply = SupplyOf(atlas, log, fonts);
        supply.StartFrame();
        supply.TryGet(font: 0, Size, Glyph, out _);
        var rasterizing = new ThreadOfItsOwn(() => supply.Rasterize());

        var failure = Assert.Throws<InvalidOperationException>(rasterizing.Join);

        Assert.That(failure!.Message, Is.EqualTo(ThrowingFontFace.Reason));

        // The frame thread never saw it, and the glyph the broken face was asked for is out of the way, so
        // the frames after it go on drawing.
        supply.StartFrame();
        supply.TryGet(font: 1, Size, Glyph, out _);
        RasterizeOnAThreadOfItsOwn(supply);
        supply.StartFrame();
        Assert.That(supply.TryGet(font: 1, Size, Glyph, out _), Is.True);
    }

    // The boundary the frame thread's zero-byte rule needs: the set of what a frame asked for cannot grow
    // (work/m4-frame-bench/goal.md), so a frame stops counting and asking once it has filled it, and the
    // glyphs past that are drawn by the frames after it.
    [Test]
    public void TryGet_MoreMissingGlyphsInOneFrameThanItMayAskFor_LeavesTheRestToTheFramesAfterIt()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(pageSize: 512, pageCount: 1, Padding);
        var supply = SupplyOf(atlas, log, BoxFonts.Ready(log.CreateLogger("engine:text")));

        supply.StartFrame();
        var missing = 0;
        for (var glyph = Glyph; glyph < Glyph + MoreThanAFrameMayAskFor; glyph++)
        {
            if (!supply.TryGet(font: 0, Size, glyph, out _))
            {
                missing++;
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(missing, Is.EqualTo(MoreThanAFrameMayAskFor), "the atlas held none of them yet");
            Assert.That(
                supply.Statistics.Pending,
                Is.EqualTo(MostAskedPerFrame),
                "the frame counted what it could ask for and no more");
        });
    }

    // The same boundary for the frame thread's map of where every glyph sits: it is made at what the atlas
    // has room for and is never filled past it. A glyph with nothing to draw - a space - is cached without
    // taking room on a page, so enough of them are the one way past that room, and the glyphs they crowd out
    // are asked for again like any the frame thread did not keep up with.
    [Test]
    public void TryGet_MoreGlyphsWithNothingToDrawThanTheAtlasHasRoomFor_HoldsItsRoomfulAndAsksForTheRest()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var atlas = new GlyphAtlas(pageSize: 1, pageCount: 1, padding: 0);
        var supply = SupplyOf(atlas, log, BoxFonts.Ready(log.CreateLogger("engine:text")));
        Assert.That(atlas.GlyphsItHasRoomFor, Is.EqualTo(1), "a page of one pixel holds one glyph");

        supply.StartFrame();
        AskForASpaceAtEverySize(supply);
        RasterizeOnAThreadOfItsOwn(supply);
        supply.StartFrame();
        AskForASpaceAtEverySize(supply);
        RasterizeOnAThreadOfItsOwn(supply);
        supply.StartFrame();
        var found = AskForASpaceAtEverySize(supply);

        Assert.That(found, Is.EqualTo(atlas.GlyphsItHasRoomFor), "the map never held more than its room");
        Assert.That(
            supply.Statistics.Pending,
            Is.EqualTo(SpaceSizes.Length - atlas.GlyphsItHasRoomFor),
            "the frame asks again for the ones it could not keep");
    }

    private static GlyphSupply SupplyOf(GlyphAtlas atlas, JsonLinesLog log, FontLibrary fonts) =>
        new(atlas, fonts, Budget, log.CreateLogger("engine:text"));

    // One glyph of every font the library holds, which is more than the atlas can keep at once.
    private static int AskForEveryGlyph(GlyphSupply supply)
    {
        var missing = 0;
        for (var font = 0; font < Asked; font++)
        {
            if (!supply.TryGet(font, Size, Glyph, out _))
            {
                missing++;
            }
        }

        return missing;
    }

    // One space for each size, which are different cached glyphs and all have nothing to draw.
    private static int AskForASpaceAtEverySize(GlyphSupply supply)
    {
        var found = 0;
        foreach (var size in SpaceSizes)
        {
            if (supply.TryGet(font: 0, size, Space, out _))
            {
                found++;
            }
        }

        return found;
    }

    private static void RasterizeOnAThreadOfItsOwn(GlyphSupply supply)
    {
        var rasterizing = new ThreadOfItsOwn(() => supply.Rasterize());
        rasterizing.Join();
    }

    private static string[] ErrorsIn(MemoryStream written) =>
        [.. new StreamReader(new MemoryStream(written.ToArray())).ReadToEnd()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.Contains(AnErrorLine, StringComparison.Ordinal))];
}
