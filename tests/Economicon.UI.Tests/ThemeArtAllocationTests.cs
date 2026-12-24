// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What reading a style's font and icon costs on a frame (goal work/m5-themes-text, *Performance*): a frame
/// asks for both for every widget it draws, so neither may touch the heap. The looking up happens once, when
/// the theme changes, and is not measured here.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ThemeArtAllocationTests
{
    private const int WarmUpReads = 20;
    private const int MeasuredReads = 10_000;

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

    private JsonLinesLog _log = null!;
    private TestFolder _folder = null!;
    private ResolvedTheme _theme = null!;
    private ThemeArt _art = null!;

    [SetUp]
    public void SetUp()
    {
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _folder = TestFolder.Create();
        using var packs = ThemePacks.Open(_folder, ATableWithAFont);
        var themes = new ThemeLibrary();
        Assert.That(ThemePacks.Loaded(themes, packs).Errors, Is.Empty);
        var files = new FontFiles();
        var fonts = new FontLibrary(files.Read, BoxFonts.LargestFontBytes, _log.CreateLogger("engine:text"));
        fonts.Register(new NamespacedId("testpack.themes:body"), files.Of(new BoxFontFace()));
        _theme = themes.Resolve(new NamespacedId("testpack.themes:plain"));
        _art = ThemeArt.Of(_theme, fonts, packs.Lookup, NoIconIsAsked, []);
    }

    [TearDown]
    public void TearDown()
    {
        _folder.Dispose();
        _log.Dispose();
    }

    [Test]
    public void FontOf_ReadOverAndOver_AllocatesNothing()
    {
        var table = _theme.StyleOf(WidgetTree.Table, null);
        var read = PackFontResult.NoFont;

        var allocated = Allocation.Measure(WarmUpReads, MeasuredReads, _ => read = _art.FontOf(table));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(read, Is.Not.EqualTo(PackFontResult.NoFont), "the font the measured reads returned");
        });
    }

    [Test]
    public void IconOf_ReadOverAndOver_AllocatesNothing()
    {
        var table = _theme.StyleOf(WidgetTree.Table, null);
        ArtTexture? read = null;

        var allocated = Allocation.Measure(WarmUpReads, MeasuredReads, _ => read = _art.IconOf(table));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(read, Is.Null, "this theme's table names no icon");
        });
    }

    // This theme names no icon, so being asked for a texture would be a failure of the lookup.
    private static ArtTexture NoIconIsAsked(NamespacedId icon) =>
        throw new InvalidOperationException($"No texture should have been asked for, and '{icon}' was.");
}
