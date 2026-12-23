// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The font and the icon a resolved theme's styles name, looked up once per theme change (goal
/// work/m5-themes-text, T5): a font ID becomes the number its face is read by and an icon ID the texture the
/// renderer loads, so a frame reads both out of an array. A style naming a font nothing registered or an icon
/// no pack holds is a fault with the pack, file and line of the style that named it. The texture a real
/// renderer loads is <c>Economicon.UI.Rendering.Tests.ThemeIconTests</c>'s to prove; nothing here needs a GPU.
/// </summary>
public class ThemeArtTests
{
    private const string Plain = "testpack.themes:plain";

    private const string Body = "testpack.themes:body";

    private const string Icon = "testpack.themes:icon";

    private const string ATableWithAFont = """
        [
          { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-table",
            "theme": "testpack.themes:plain",
            "widget": "engine:table",
            "font": "testpack.themes:body"
          }
        ]
        """;

    private const string ATableWithAnIcon = """
        [
          { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-table",
            "theme": "testpack.themes:plain",
            "widget": "engine:table",
            "icon": "testpack.themes:icon"
          }
        ]
        """;

    private const string ATableWithNeither = """
        [
          { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-table",
            "theme": "testpack.themes:plain",
            "widget": "engine:table",
            "height": { "pixels": 22 }
          }
        ]
        """;

    [Test]
    public void Of_AStyleNamingARegisteredFont_IsTheNumberThatFontsFaceIsReadBy()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var folder = TestFolder.Create();
        using var packs = ThemePacks.Open(folder, ATableWithAFont);
        var themes = new ThemeLibrary();
        Assert.That(ThemePacks.Loaded(themes, packs).Errors, Is.Empty);
        var files = new FontFiles();
        var face = new BoxFontFace();
        var fonts = new FontLibrary(files.Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));
        var registered = fonts.Register(new NamespacedId(Body), files.Of(face));
        new ThreadOfItsOwn(() => fonts.Load()).Join();
        var theme = themes.Resolve(new NamespacedId(Plain));
        var faults = new List<ContentError>();

        var art = ThemeArt.Of(theme, fonts, packs.Lookup, NoIconIsAsked, faults);

        var table = theme.StyleOf(WidgetTree.Table, null);
        Assert.Multiple(() =>
        {
            Assert.That(faults, Is.Empty);
            Assert.That(art.FontOf(table), Is.EqualTo(registered));
            Assert.That(fonts.TryFace(art.FontOf(table), out var read), Is.True);
            Assert.That(read, Is.SameAs(face), "the face the library read that font's file into");
        });
    }

    [Test]
    public void Of_AStyleNamingAFontNothingRegistered_ReportsThePackFileAndLineOfThatStyle()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var folder = TestFolder.Create();
        using var packs = ThemePacks.Open(folder, ATableWithAFont);
        var themes = new ThemeLibrary();
        Assert.That(ThemePacks.Loaded(themes, packs).Errors, Is.Empty);
        var fonts = new FontLibrary(
            new FontFiles().Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));
        var theme = themes.Resolve(new NamespacedId(Plain));
        var faults = new List<ContentError>();

        var art = ThemeArt.Of(theme, fonts, packs.Lookup, NoIconIsAsked, faults);

        var table = theme.StyleOf(WidgetTree.Table, null);
        var fault = faults.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingReference));
            Assert.That(fault.Message, Does.Contain(Body));
            Assert.That(fault.Ids, Does.Contain(Body));
            Assert.That(fault.Where.Pack, Is.EqualTo("testpack.themes"));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/themes.json"));
            Assert.That(fault.Where.Line, Is.GreaterThan(0));
            Assert.That(art.FontOf(table), Is.EqualTo(PackFontResult.NoFont), "nothing to draw its text with");
        });
    }

    [Test]
    public void Of_AStyleSettingNoFont_HasNoFont()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var folder = TestFolder.Create();
        using var packs = ThemePacks.Open(folder, ATableWithNeither);
        var themes = new ThemeLibrary();
        Assert.That(ThemePacks.Loaded(themes, packs).Errors, Is.Empty);
        var fonts = new FontLibrary(
            new FontFiles().Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));
        var theme = themes.Resolve(new NamespacedId(Plain));
        var faults = new List<ContentError>();

        var art = ThemeArt.Of(theme, fonts, packs.Lookup, NoIconIsAsked, faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults, Is.Empty, "a style that names no font is no fault of the pack's");
            Assert.That(
                art.FontOf(theme.StyleOf(WidgetTree.Table, null)), Is.EqualTo(PackFontResult.NoFont));
            Assert.That(art.FontOf(ResolvedTheme.NothingStyled), Is.EqualTo(PackFontResult.NoFont));
        });
    }

    [Test]
    public void Of_AStyleNamingAnIconNoPackHolds_ReportsThePackFileAndLineOfThatStyle()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var folder = TestFolder.Create();
        using var packs = ThemePacks.Open(folder, ATableWithAnIcon);
        var themes = new ThemeLibrary();
        Assert.That(ThemePacks.Loaded(themes, packs).Errors, Is.Empty);
        var fonts = new FontLibrary(
            new FontFiles().Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));
        var theme = themes.Resolve(new NamespacedId(Plain));
        var faults = new List<ContentError>();

        var art = ThemeArt.Of(theme, fonts, packs.Lookup, NoIconIsAsked, faults);

        var fault = faults.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
            Assert.That(fault.Message, Does.Contain(Icon).And.Contain("art/testpack.themes/icon.png"));
            Assert.That(fault.Ids, Does.Contain(Icon));
            Assert.That(fault.Where.Pack, Is.EqualTo("testpack.themes"));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/themes.json"));
            Assert.That(fault.Where.Line, Is.GreaterThan(0));
            Assert.That(
                art.IconOf(theme.StyleOf(WidgetTree.Table, null)),
                Is.Null,
                "and no texture was asked for, which NoIconIsAsked would have thrown over");
        });
    }

    [Test]
    public void Of_AStyleSettingNoIcon_HasNoIcon()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var folder = TestFolder.Create();
        using var packs = ThemePacks.Open(folder, ATableWithNeither);
        var themes = new ThemeLibrary();
        Assert.That(ThemePacks.Loaded(themes, packs).Errors, Is.Empty);
        var fonts = new FontLibrary(
            new FontFiles().Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));
        var theme = themes.Resolve(new NamespacedId(Plain));
        var faults = new List<ContentError>();

        var art = ThemeArt.Of(theme, fonts, packs.Lookup, NoIconIsAsked, faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults, Is.Empty);
            Assert.That(art.IconOf(theme.StyleOf(WidgetTree.Table, null)), Is.Null);
            Assert.That(art.IconOf(ResolvedTheme.NothingStyled), Is.Null);
        });
    }

    [Test]
    public void FontOf_ANumberThatIsNoStyleOfTheTheme_IsRefused()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var folder = TestFolder.Create();
        using var packs = ThemePacks.Open(folder, ATableWithNeither);
        var themes = new ThemeLibrary();
        Assert.That(ThemePacks.Loaded(themes, packs).Errors, Is.Empty);
        var fonts = new FontLibrary(
            new FontFiles().Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));
        var theme = themes.Resolve(new NamespacedId(Plain));

        var art = ThemeArt.Of(theme, fonts, packs.Lookup, NoIconIsAsked, []);

        Assert.Multiple(() =>
        {
            Assert.That(() => art.FontOf(theme.Count), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => art.IconOf(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
        });
    }

    // The icon source of a test whose theme names no icon a pack holds: being asked for a texture is the
    // failure the test is watching for, and no texture can be made without a GPU anyway.
    private static ArtTexture NoIconIsAsked(NamespacedId icon) =>
        throw new InvalidOperationException($"No texture should have been asked for, and '{icon}' was.");
}
