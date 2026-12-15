// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Fonts as pack files (design section 7, goal work/m4-text *Moddability*): a font ID names a file inside a
/// pack, so the pack a game ships its own fonts in and a mod that replaces one go through the same layered
/// lookup and the same registration call. The packs here are committed under <c>testmods/packs</c>. These
/// tests read their box font files (<see cref="BoxFontFile"/>), the cheap stand-in for a resolution order or
/// an error case; the real TrueType files beside them are what
/// <c>Economicon.UI.Rendering.Tests.PackFontDrawingTests</c> draws. The base pack's font and the mod's
/// replacement differ in the one number that changes how wide text comes out, so a laid-out width says which
/// of the two a font was read from.
/// </summary>
public class PackFontTests
{
    private const string BasePackId = "testpack.fonts-base";
    private const string ModPackId = "testpack.fonts-mod";

    private const string BodyFont = BasePackId + ":body";
    private const string DisplayFont = ModPackId + ":display";
    private const string DamagedFont = ModPackId + ":damaged";

    private const string BodyFile = "fonts/" + BasePackId + "/body.ttf";

    private const int Size = 24;
    private const int NoWrap = 1000;

    /// <summary>
    /// What "abc" is wide in the base pack's font, whose narrowest box is 2 sixths of the pixel size: the
    /// advances 10, 14 and 18 of the glyphs for a, b and c at size 24.
    /// </summary>
    private const int AbcInTheBasePacksFont = 42;

    /// <summary>The same text in the mod's replacement, whose narrowest box is 3 sixths: 14, 18 and 22.</summary>
    private const int AbcInTheModsFont = 54;

    /// <summary>And in the font the mod adds, whose narrowest box is 4 sixths: 18, 22 and 26.</summary>
    private const int AbcInTheFontTheModAdds = 66;

    private static readonly string[] TheBodyFont = [BodyFont];

    private static readonly string[] TheFontTheModAdds = [DisplayFont];

    private static string PacksRoot => Path.Combine(AppContext.BaseDirectory, "testpacks");

    private static ImmutableArray<string> BasePackAlone =>
        [Path.Combine(PacksRoot, "testpack-base-game-fonts")];

    private static ImmutableArray<string> BasePackAndTheMod =>
        [Path.Combine(PacksRoot, "testpack-base-game-fonts"), Path.Combine(PacksRoot, "testpack-mod-fonts")];

    [Test]
    public void FileOf_AFontId_IsTheFontUnderThePackThatNamesIt()
    {
        Assert.That(FontLibrary.FileOf(new NamespacedId(BodyFont)), Is.EqualTo(BodyFile));
    }

    [Test]
    public void RegisterFromPacks_AFontTheBasePackHolds_LaysOutWithThatFilesMetrics()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var packs = PackSet.Open(BasePackAlone);
        var fonts = Library(log);

        var registered = fonts.RegisterFromPacks(packs.Lookup, new NamespacedId(BodyFont));
        Read(fonts);

        Assert.That(registered.Error, Is.Null);
        Assert.That(registered.Ok, Is.True);
        Assert.That(fonts.Registered(registered.Font).State, Is.EqualTo(FontState.Ready));
        Assert.That(WidthOfAbc(fonts, registered.Font), Is.EqualTo(AbcInTheBasePacksFont));
    }

    [Test]
    public void RegisterFromPacks_AFontAModReplaces_LaysOutWithTheModsFileAndNotTheBasePacks()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var packs = PackSet.Open(BasePackAndTheMod);
        var fonts = Library(log);

        var registered = fonts.RegisterFromPacks(packs.Lookup, new NamespacedId(BodyFont));
        Read(fonts);

        Assert.That(registered.Error, Is.Null);
        Assert.That(WidthOfAbc(fonts, registered.Font), Is.EqualTo(AbcInTheModsFont));
        Assert.That(WidthOfAbc(fonts, registered.Font), Is.Not.EqualTo(AbcInTheBasePacksFont));
    }

    [Test]
    public void RegisterFromPacks_AFontAModAddsUnderItsOwnId_LaysOutWithTheModsFile()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var packs = PackSet.Open(BasePackAndTheMod);
        var fonts = Library(log);

        var registered = fonts.RegisterFromPacks(packs.Lookup, new NamespacedId(DisplayFont));
        Read(fonts);

        Assert.That(registered.Error, Is.Null);
        Assert.That(WidthOfAbc(fonts, registered.Font), Is.EqualTo(AbcInTheFontTheModAdds));
    }

    [Test]
    public void RegisterFromPacks_AFontNoPackHolds_GivesAnErrorNamingTheFontAndTheFileItLookedFor()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var packs = PackSet.Open(BasePackAlone);
        var fonts = Library(log);

        var registered = fonts.RegisterFromPacks(packs.Lookup, new NamespacedId(DisplayFont));

        Assert.That(registered.Ok, Is.False);
        Assert.That(registered.Error!.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
        Assert.That(registered.Error.Ids, Is.EqualTo(TheFontTheModAdds));
        Assert.That(registered.Error.Where.Path, Is.EqualTo("fonts/" + ModPackId + "/display.ttf"));
        Assert.That(fonts.Count, Is.Zero);
    }

    [Test]
    public void RegisterFromPacks_AFontFileOverTheLimit_GivesAnErrorNamingTheFontThePackAndTheFile()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var packs = PackSet.Open(BasePackAlone);

        // Smaller than the box font file the base pack holds, which is ten bytes.
        var fonts = new FontLibrary(BoxFontFile.Read, largestFontBytes: 4, log.CreateLogger("engine:text"));

        var registered = fonts.RegisterFromPacks(packs.Lookup, new NamespacedId(BodyFont));

        Assert.That(registered.Ok, Is.False);
        Assert.That(registered.Error!.Kind, Is.EqualTo(ContentErrorKind.FileTooLarge));
        Assert.That(registered.Error.Ids, Is.EqualTo(TheBodyFont));
        Assert.That(registered.Error.Where.Pack, Is.EqualTo(BasePackId));
        Assert.That(registered.Error.Where.Path, Is.EqualTo(BodyFile));
        Assert.That(registered.Error.Message, Does.Contain("4"));
        Assert.That(fonts.Count, Is.Zero);
    }

    [Test]
    public void Load_AFontFileTheRasterizerRejects_LogsAnErrorNamingTheFontThePackAndTheFile()
    {
        var written = new MemoryStream();
        using var packs = PackSet.Open(BasePackAndTheMod);
        FontLibrary fonts;
        PackFontResult registered;

        // The log is closed before its lines are read, because the stream is written through a buffer.
        using (var log = new JsonLinesLog(written, world: 1, LogLevel.Information))
        {
            fonts = Library(log);
            registered = fonts.RegisterFromPacks(packs.Lookup, new NamespacedId(DamagedFont));
            Read(fonts);
        }

        Assert.That(registered.Ok, Is.True);
        Assert.That(fonts.Registered(registered.Font).State, Is.EqualTo(FontState.Unreadable));
        Assert.That(
            LoggedLines.Of(written),
            Has.One.Contains(DamagedFont)
                .And.One.Contains(ModPackId)
                .And.One.Contains("fonts/" + ModPackId + "/damaged.ttf")
                .And.One.Contains(BoxFontFile.Refusal));
    }

    [Test]
    public void Load_AFontFromAPack_LogsThePackAndTheFileItWasReadFrom()
    {
        var written = new MemoryStream();
        using var packs = PackSet.Open(BasePackAlone);
        using (var log = new JsonLinesLog(written, world: 1, LogLevel.Information))
        {
            var fonts = Library(log);
            fonts.RegisterFromPacks(packs.Lookup, new NamespacedId(BodyFont));
            Read(fonts);
        }

        Assert.That(
            LoggedLines.Of(written).Single(),
            Does.Match("\"message\":\"Read font " + BodyFont + " from pack " + BasePackId + " file "
                + BodyFile.Replace("/", "\\/", StringComparison.Ordinal) + " in [0-9]+ us\""));
    }

    private static FontLibrary Library(JsonLinesLog log) =>
        new(BoxFontFile.Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));

    // On a thread of its own, because a library refuses to read a font file on the thread that draws frames.
    private static void Read(FontLibrary fonts) => new ThreadOfItsOwn(() => fonts.Load()).Join();

    private static int WidthOfAbc(FontLibrary fonts, int font)
    {
        Assert.That(fonts.TryFace(font, out var face), Is.True);
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[8];
        return TextLayout.Of("abc", face!, Size, NoWrap, glyphs).Width;
    }
}
