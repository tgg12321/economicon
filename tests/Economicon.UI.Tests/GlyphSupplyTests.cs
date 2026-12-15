// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The atlas's per-frame update: the frame thread takes the glyphs the atlas holds and asks for the ones it
/// does not, and a thread of the caller's rasterizes what one frame's budget allows. A glyph nothing has
/// rasterized yet never holds the frame up (design section 4.2).
/// </summary>
public class GlyphSupplyTests
{
    private const int PageSize = 64;
    private const int Pages = 2;
    private const int Padding = 1;
    private const int Size = 16;
    private const int Font = 0;
    private const int A = 34;
    private const int B = 35;
    private const int Budget = 64 * 1024;

    [Test]
    public void Rasterize_OnTheThreadThatStartsTheFrames_IsRefused()
    {
        using var log = NoLog();
        var supply = SupplyOf(new GlyphAtlas(PageSize, Pages, Padding), log);
        supply.StartFrame();

        Assert.Throws<InvalidOperationException>(() => supply.Rasterize());
    }

    [Test]
    public void TryGet_AGlyphTheAtlasDoesNotHoldYet_AnswersFalseAndCountsItPending()
    {
        using var log = NoLog();
        var face = new BoxFontFace();
        var supply = SupplyOf(new GlyphAtlas(PageSize, Pages, Padding), log, face);

        supply.StartFrame();
        var found = supply.TryGet(Font, Size, A, out var placed);

        Assert.That(found, Is.False);
        Assert.That(placed, Is.EqualTo(default(AtlasGlyph)));
        Assert.That(supply.Statistics.Pending, Is.EqualTo(1));
        Assert.That(supply.Statistics.GlyphsCached, Is.Zero);
    }

    [Test]
    public void TryGet_AfterTheRasterizingHasRun_AnswersWhereTheGlyphSits()
    {
        using var log = NoLog();
        var face = new BoxFontFace();
        var supply = SupplyOf(new GlyphAtlas(PageSize, Pages, Padding), log, face);

        supply.StartFrame();
        supply.TryGet(Font, Size, A, out _);
        RasterizeOnAThreadOfItsOwn(supply);
        supply.StartFrame();
        var found = supply.TryGet(Font, Size, A, out var placed);

        var box = face.MetricsOf(A, Size);
        Assert.That(found, Is.True);
        Assert.That(placed.Width, Is.EqualTo(box.Width));
        Assert.That(placed.Height, Is.EqualTo(box.Height));
        Assert.That(supply.Statistics.GlyphsCached, Is.EqualTo(1));
        Assert.That(supply.Statistics.Pending, Is.Zero);
    }

    [Test]
    public void Rasterize_AGlyphTheFrameAskedFor_RasterizesItOnTheRasterizingThreadAndNotTheFrameThread()
    {
        using var log = NoLog();
        var face = new WatchedFontFace();
        var supply = SupplyOf(new GlyphAtlas(PageSize, Pages, Padding), log, face);

        supply.StartFrame();
        supply.TryGet(Font, Size, A, out _);
        var rasterizing = new ThreadOfItsOwn(() => supply.Rasterize());
        rasterizing.Join();

        Assert.That(face.RasterizingThreads, Is.EqualTo(new[] { rasterizing.Id }));
        Assert.That(face.RasterizingThreads, Has.No.Member(Environment.CurrentManagedThreadId));
    }

    [Test]
    public void TryGet_TheSameGlyphTwiceInOneFrame_AsksForItOnce()
    {
        using var log = NoLog();
        var face = new CountingFontFace();
        var supply = SupplyOf(new GlyphAtlas(PageSize, Pages, Padding), log, face);

        supply.StartFrame();
        supply.TryGet(Font, Size, A, out _);
        supply.TryGet(Font, Size, A, out _);
        RasterizeOnAThreadOfItsOwn(supply);

        Assert.That(face.Rasterized, Is.EqualTo(new[] { (A, Size) }));
        Assert.That(supply.Statistics.Pending, Is.EqualTo(1));
    }

    [Test]
    public void TryGet_WithTheRasterizingHeldOnAGlyph_AnswersAtOnceAndCountsThePendingGlyphs()
    {
        using var log = NoLog();
        var face = new WatchedFontFace();
        var supply = SupplyOf(new GlyphAtlas(PageSize, Pages, Padding), log, face);
        supply.StartFrame();
        supply.TryGet(Font, Size, A, out _);
        face.Hold();
        var rasterizing = new ThreadOfItsOwn(() => supply.Rasterize());
        face.WaitUntilHolding();

        // The frame thread goes on while the rasterizing thread sits inside the face.
        supply.StartFrame();
        var found = supply.TryGet(Font, Size, B, out _);

        Assert.That(found, Is.False);
        Assert.That(supply.Statistics.Pending, Is.EqualTo(1));
        face.Release();
        rasterizing.Join();
    }

    [Test]
    public void StartFrame_FromASecondThread_IsRefused()
    {
        using var log = NoLog();
        var supply = SupplyOf(new GlyphAtlas(PageSize, Pages, Padding), log);
        supply.StartFrame();

        var elsewhere = new ThreadOfItsOwn(supply.StartFrame);

        Assert.Throws<InvalidOperationException>(elsewhere.Join);
    }

    private static JsonLinesLog NoLog() => new(Stream.Null, world: 1, LogLevel.Information);

    // The library holds one font, numbered Font, over the face given; a test that never asks for a glyph
    // gets a box font, because a font number a frame may ask for has to be one the library gave out.
    private static GlyphSupply SupplyOf(GlyphAtlas atlas, JsonLinesLog log, IFontFace? face = null) =>
        new(
            atlas,
            BoxFonts.Ready(log.CreateLogger("engine:text"), new FontFiles(), face ?? new BoxFontFace()),
            Budget,
            log.CreateLogger("engine:text"));

    private static void RasterizeOnAThreadOfItsOwn(GlyphSupply supply)
    {
        var rasterizing = new ThreadOfItsOwn(() => supply.Rasterize());
        rasterizing.Join();
    }
}
