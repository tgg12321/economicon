// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A font file is untrusted input (design section 8): a broken one leaves its font unreadable, with the
/// font's ID in the log, and never takes the process with it. These go through the library, because that is
/// the one path a game or a mod's font takes.
/// </summary>
internal sealed class TrueTypeFontRefusalTests
{
    private const int LargestFontBytes = 4 * 1024 * 1024;

    private static readonly NamespacedId Broken = new("testpack:broken");

    [Test]
    public void Read_AFontWhoseCompositeGlyphRefersToItself_ThrowsInvalidDataException()
    {
        // This directory mutation makes A (glyph 34) reach a composite whose first child is glyph 34.
        var file = CorruptedFonts.WithByteChanged(TestFonts.Syncopate(), at: 231, value: 0xD4);

        var refused = Assert.Throws<InvalidDataException>(() => TrueTypeFonts.Read(file));

        Assert.That(refused!.Message, Does.Contain("cycle"));
    }

    [Test]
    public void Read_ACompositeChainDeeperThanTheLimit_ThrowsInvalidDataException()
    {
        var file = CorruptedFonts.WithCompositeChain(TestFonts.Syncopate(), CompositeGlyphs.MaximumDepth + 1);

        var refused = Assert.Throws<InvalidDataException>(() => TrueTypeFonts.Read(file));

        Assert.That(refused!.Message, Does.Contain("nesting exceeds"));
    }

    [Test]
    public void Read_ACompositeChainAtTheLimit_ReadsTheFont()
    {
        var file = CorruptedFonts.WithCompositeChain(TestFonts.Syncopate(), CompositeGlyphs.MaximumDepth);

        Assert.That(() => TrueTypeFonts.Read(file), Throws.Nothing);
    }

    [Test]
    public void Load_AFileCutShort_LeavesTheFontUnreadableAndNamesIt(
        [Values(200, 1000, 20_000)] int bytes)
    {
        var refusal = Refuse(CorruptedFonts.Truncated(TestFonts.Syncopate(), bytes));

        Assert.That(refusal.State, Is.EqualTo(FontState.Unreadable));
        Assert.That(refusal.Lines, Has.One.Contains(Broken.ToString()));
    }

    [Test]
    public void Load_BytesThatAreNoFont_LeavesTheFontUnreadableAndNamesIt()
    {
        var refusal = Refuse(CorruptedFonts.RandomBytes(40_000, seed: 20_261_211));

        Assert.That(refusal.State, Is.EqualTo(FontState.Unreadable));
        Assert.That(refusal.Lines, Has.One.Contains(Broken.ToString()));
    }

    // The reader looks each of these up the moment it opens a file and fails its own way without one, so
    // the engine refuses the file first (progress.md, T7).
    [Test]
    public void Load_AFontMissingATableTheReaderNeeds_LeavesTheFontUnreadableAndNamesIt(
        [Values("cmap", "hhea", "hmtx", "head", "maxp", "loca", "glyf")] string table)
    {
        var refusal = Refuse(CorruptedFonts.WithTableRenamed(TestFonts.Syncopate(), table));

        Assert.That(refusal.State, Is.EqualTo(FontState.Unreadable));
        Assert.That(refusal.Lines, Has.One.Contains(Broken.ToString()));
    }

    [Test]
    public void Load_AFontWhoseTableStartsPastItsEnd_LeavesTheFontUnreadableAndNamesIt(
        [Values("glyf", "loca", "maxp", "head")] string table)
    {
        var refusal = Refuse(CorruptedFonts.WithTableOffsetPastTheFile(TestFonts.Syncopate(), table));

        Assert.That(refusal.State, Is.EqualTo(FontState.Unreadable));
        Assert.That(refusal.Lines, Has.One.Contains(Broken.ToString()));
    }

    [Test]
    public void Load_AFontWhoseHeaderIsZeroed_LeavesTheFontUnreadableAndNamesIt()
    {
        var refusal = Refuse(CorruptedFonts.WithTableZeroed(TestFonts.Syncopate(), "head"));

        Assert.That(refusal.State, Is.EqualTo(FontState.Unreadable));
        Assert.That(refusal.Lines, Has.One.Contains(Broken.ToString()));
    }

    [Test]
    public void Register_AFontFileOverTheSizeLimit_ThrowsNamingTheFont()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var fonts = new FontLibrary(
            TrueTypeFonts.Read, TestFonts.Syncopate().Length - 1, log.CreateLogger("engine:text"));

        var refused = Assert.Throws<ArgumentException>(() => fonts.Register(Broken, TestFonts.Syncopate()));

        Assert.That(refused.Message, Does.Contain(Broken.ToString()));
    }

    [Test]
    public void Load_ABrokenFontBeforeAGoodOne_ReadsTheGoodOneAllTheSame()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var fonts = new FontLibrary(
            TrueTypeFonts.Read, LargestFontBytes, log.CreateLogger("engine:text"));
        fonts.Register(Broken, CorruptedFonts.Truncated(TestFonts.Syncopate(), 1000));
        var good = fonts.Register(new NamespacedId("testpack:body"), TestFonts.Syncopate());

        new ThreadOfItsOwn(() => fonts.Load()).Join();

        Assert.That(fonts.TryFace(good, out var face), Is.True);
        Assert.That(face!.GlyphFor('A'), Is.Not.EqualTo(face.MissingGlyph));
    }

    /// <summary>Registers one broken file, reads it off the frame thread, and reports what came of it.</summary>
    private static (FontState State, string[] Lines) Refuse(byte[] file)
    {
        var lines = new MemoryStream();
        FontLibrary fonts;
        int font;
        using (var log = new JsonLinesLog(lines, world: 1, LogLevel.Information))
        {
            fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, log.CreateLogger("engine:text"));
            font = fonts.Register(Broken, file);
            new ThreadOfItsOwn(() => fonts.Load()).Join();
        }

        return (fonts.Registered(font).State, LoggedLines.Of(lines));
    }
}
