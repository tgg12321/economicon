// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a frame does while a font is still being read: it draws on. Reading a font file is heavy one-off work
/// off the frame thread (design section 4.2), so the frame that asks for a glyph of a font nobody has read
/// yet is answered at once, counts the glyph pending, and has it in a later frame.
/// </summary>
public class GlyphSupplyFontLoadTests
{
    private const int PageSize = 512;
    private const int Padding = 1;
    private const int Size = 16;
    private const int Glyph = 34;
    private const int Budget = 64 * 1024;

    [Test]
    public void TryGet_AGlyphOfAFontStillBeingRead_AnswersAtOnceAndCountsItPending()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        var font = fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());
        var supply = Supply(fonts, log);

        files.Hold();
        var loading = new ThreadOfItsOwn(() => fonts.Load());
        files.WaitUntilHolding();

        supply.StartFrame();
        var found = supply.TryGet(font, Size, Glyph, out var placed);

        Assert.That(found, Is.False);
        Assert.That(placed, Is.EqualTo(default(AtlasGlyph)));
        Assert.That(supply.Statistics.Pending, Is.EqualTo(1));
        Assert.That(fonts.Registered(font).State, Is.EqualTo(FontState.Loading));

        files.Release();
        loading.Join();
    }

    [Test]
    public void TryGet_TheFramesAfterAFontIsRead_HaveItsGlyph()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        var font = fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());
        var supply = Supply(fonts, log);

        supply.StartFrame();
        supply.TryGet(font, Size, Glyph, out _);
        OffThisThread(() => fonts.Load());
        supply.StartFrame();
        supply.TryGet(font, Size, Glyph, out _);
        OffThisThread(() => supply.Rasterize());
        supply.StartFrame();

        Assert.That(supply.TryGet(font, Size, Glyph, out var placed), Is.True);
        Assert.That(placed.Width, Is.GreaterThan(0));
    }

    [Test]
    public void TryGet_AGlyphOfAFontTheReaderRejected_IsNeverThereAndStaysPending()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var fonts = Library(new FontFiles(), log);
        var font = fonts.Register(new NamespacedId("testpack:damaged"), FontFiles.Damaged);
        var supply = Supply(fonts, log);
        OffThisThread(() => fonts.Load());

        supply.StartFrame();
        var found = supply.TryGet(font, Size, Glyph, out _);
        OffThisThread(() => supply.Rasterize());
        supply.StartFrame();

        Assert.That(found, Is.False);
        Assert.That(supply.TryGet(font, Size, Glyph, out _), Is.False);
        Assert.That(supply.Statistics.Pending, Is.EqualTo(1));
        Assert.That(supply.Statistics.GlyphsCached, Is.Zero, "nothing was rasterized for it");
    }

    [Test]
    public void TryGet_ANumberNoFontWasRegisteredUnder_Throws()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var supply = Supply(Library(new FontFiles(), log), log);

        supply.StartFrame();

        Assert.Throws<ArgumentOutOfRangeException>(() => supply.TryGet(0, Size, Glyph, out _));
    }

    [Test]
    public void Load_OnTheThreadThatDrawsTheFrames_Refuses()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());
        var supply = Supply(fonts, log);
        supply.StartFrame();

        var refused = Assert.Throws<InvalidOperationException>(() => fonts.Load());

        Assert.That(refused.Message, Does.Contain("frame thread"));
    }

    private static FontLibrary Library(FontFiles files, JsonLinesLog log) =>
        new(files.Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));

    private static GlyphSupply Supply(FontLibrary fonts, JsonLinesLog log) =>
        new(new GlyphAtlas(PageSize, pageCount: 1, Padding), fonts, Budget, log.CreateLogger("engine:text"));

    private static void OffThisThread(Action work)
    {
        var thread = new ThreadOfItsOwn(work);
        thread.Join();
    }
}
