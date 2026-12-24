// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The committed data mod: a pack with no code beside the pack standing in for a game's own look, patching
/// one colour and the font of a style and rewording one text (goal.md, <i>A data mod restyles and rewords</i>).
/// Both packs are loaded through the one content load a game runs, so what these read back is what a player
/// who dropped the mod in would see; and the same load without the mod is the base look and wording again.
/// </summary>
public class ThemeModPackTests
{
    /// <summary>The theme the mod patches a style of, which is the base pack's plain one.</summary>
    private const string PlainTheme = "testpack.themes:plain";
    private const string BaseFont = "testpack.themes:body";
    private const string ModFont = "testpack.themes-mod:display";
    private const string PlainLine = "testpack.themes:plain-line";

    private const int LargestFontBytes = 4 * 1024;

    private const int BaseFocusMarkThickness = 2;
    private const int ModFocusMarkThickness = 4;

    /// <summary>The base pack's wording of that text, and the mod's.</summary>
    private const string BaseWording = "Test text one.";

    private const string ModWording = "Test text one, reworded by a mod.";

    /// <summary>The base pack's wording in the second language, which the mod leaves alone.</summary>
    private const string SecondLanguageWording = "Test text one, second language.";

    private static Rgba BaseSurface => new(255, 255, 255, 255);

    private static Rgba ModSurface => new(75, 107, 50, 255);

    private static Rgba BaseForeground => new(27, 27, 27, 255);

    /// <summary>The base pack's focus mark, and the mod's, each with the thickness its pack sets.</summary>
    private static Rgba BaseFocusMark => new(59, 110, 165, 255);

    private static Rgba ModFocusMark => new(224, 138, 43, 255);

    /// <summary>The base pack's grid across a chart's plot, and the mod's, with the plot behind both.</summary>
    private static Rgba BaseChartGrid => new(43, 53, 66, 255);

    private static Rgba ModChartGrid => new(217, 79, 43, 255);

    private static Rgba BaseChartPlot => new(16, 24, 32, 255);

    [Test]
    public void Load_TheDataModBesideTheBasePack_PatchesThatColourAndFontAndLeavesTheRestOfTheStyle()
    {
        using var loaded = Loaded(withTheMod: true);

        var table = loaded.Theme.Style(TableStyle(loaded.Theme));
        Assert.Multiple(() =>
        {
            Assert.That(table.Surface, Is.EqualTo(ModSurface), "the colour the mod patched");
            Assert.That(table.Font, Is.EqualTo(new NamespacedId(ModFont)), "the font the mod patched");
            Assert.That(table.Foreground, Is.EqualTo(BaseForeground), "a colour the mod left alone");
            Assert.That(table.FontSize, Is.EqualTo(14), "a size the mod left alone");
        });
    }

    [Test]
    public void Load_TheBasePackAlone_IsTheBaseColourAndFontAgain()
    {
        using var loaded = Loaded(withTheMod: false);

        var table = loaded.Theme.Style(TableStyle(loaded.Theme));
        Assert.Multiple(() =>
        {
            Assert.That(table.Surface, Is.EqualTo(BaseSurface), "the base pack's colour");
            Assert.That(table.Font, Is.EqualTo(new NamespacedId(BaseFont)), "the base pack's font");
        });
    }

    /// <summary>
    /// The mark round the widget holding the keyboard is the theme's too, under a slot that is no widget
    /// kind: a pack with no code in it patches its colour and its thickness, so a game can be told where the
    /// keyboard is in a look of the player's own.
    /// </summary>
    [Test]
    public void Load_TheDataModBesideTheBasePack_PatchesTheColourAndTheThicknessOfTheFocusMark()
    {
        using var loaded = Loaded(withTheMod: true);

        var mark = loaded.Theme.Style(FocusMarkStyle(loaded.Theme));
        Assert.Multiple(() =>
        {
            Assert.That(mark.Accent, Is.EqualTo(ModFocusMark), "the colour the mod patched");
            Assert.That(mark.Thickness, Is.EqualTo(ModFocusMarkThickness), "the thickness the mod patched");
        });
    }

    [Test]
    public void Load_TheBasePackAlone_IsTheBaseFocusMarkAgain()
    {
        using var loaded = Loaded(withTheMod: false);

        var mark = loaded.Theme.Style(FocusMarkStyle(loaded.Theme));
        Assert.Multiple(() =>
        {
            Assert.That(mark.Accent, Is.EqualTo(BaseFocusMark));
            Assert.That(mark.Thickness, Is.EqualTo(BaseFocusMarkThickness));
        });
    }

    /// <summary>
    /// A chart is styled by its widget kind like anything else, so a pack with no code in it restyles one by
    /// patching that style's def. Without it a game's charts would be the only screen a mod could not touch.
    /// </summary>
    [Test]
    public void Load_TheDataModBesideTheBasePack_PatchesTheGridOfTheChartAndLeavesItsPlotAndLabels()
    {
        using var loaded = Loaded(withTheMod: true);

        var chart = loaded.Theme.Style(ChartStyle(loaded.Theme));
        Assert.Multiple(() =>
        {
            Assert.That(chart.Grid, Is.EqualTo(ModChartGrid), "the grid the mod patched");
            Assert.That(chart.Background, Is.EqualTo(BaseChartPlot), "the plot the mod left alone");
        });
    }

    [Test]
    public void Load_TheBasePackAlone_IsTheBaseChartGridAgain()
    {
        using var loaded = Loaded(withTheMod: false);

        Assert.That(loaded.Theme.Style(ChartStyle(loaded.Theme)).Grid, Is.EqualTo(BaseChartGrid));
    }

    [Test]
    public void Load_TheDataModBesideTheBasePack_RewordsThatTextAndLeavesTheOtherLanguage()
    {
        using var loaded = Loaded(withTheMod: true);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Wording("en"), Is.EqualTo(ModWording), "the wording the mod replaced");
            Assert.That(
                loaded.Wording("xx"), Is.EqualTo(SecondLanguageWording), "the language the mod left alone");
        });
    }

    [Test]
    public void Load_TheBasePackAlone_IsTheBaseWordingAgain()
    {
        using var loaded = Loaded(withTheMod: false);

        Assert.That(loaded.Wording("en"), Is.EqualTo(BaseWording));
    }

    /// <summary>
    /// The font a mod added and patched a style to: a host registers the fonts the loaded styles name, so a
    /// data mod can point a style at a font of its own and the theme's art has that font's number. Without
    /// it a mod could change colours and never the font a widget is written in.
    /// </summary>
    [Test]
    public void RegisterTheFontsTheStylesName_WithTheDataModLoaded_RegistersTheFontTheModAddedAndNamed()
    {
        using var loaded = Loaded(withTheMod: true);
        var faults = new List<ContentError>();

        var registered = loaded.Content.RegisterTheFontsTheStylesName(faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults, Is.Empty, "both packs hold the font files their styles name");
            // The mod's patch put its own font on the only style that named one, so the base pack's font is
            // no font of the look any more and nothing reads its file.
            Assert.That(
                Ids(loaded.Fonts),
                Is.EqualTo(new[] { ModFont }),
                "the fonts the loaded styles name, in the order the styles declare them");
            Assert.That(registered, Is.EqualTo(1));
        });
    }

    [Test]
    public void RegisterTheFontsTheStylesName_WithTheBasePackAlone_RegistersTheBasePacksFont()
    {
        using var loaded = Loaded(withTheMod: false);
        var faults = new List<ContentError>();

        var registered = loaded.Content.RegisterTheFontsTheStylesName(faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults, Is.Empty);
            Assert.That(registered, Is.EqualTo(1));
            Assert.That(Ids(loaded.Fonts), Is.EqualTo(new[] { BaseFont }));
        });
    }

    /// <summary>
    /// Calling it twice registers nothing the second time: a host that loads content again over the same
    /// font library would otherwise be refused, because a font is registered under its ID once.
    /// </summary>
    [Test]
    public void RegisterTheFontsTheStylesName_CalledTwice_RegistersNothingTheSecondTime()
    {
        using var loaded = Loaded(withTheMod: true);
        var faults = new List<ContentError>();
        loaded.Content.RegisterTheFontsTheStylesName(faults);

        var again = loaded.Content.RegisterTheFontsTheStylesName(faults);

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.Zero);
            Assert.That(faults, Is.Empty);
        });
    }

    private static int TableStyle(ResolvedTheme theme) => theme.StyleOf(WidgetTree.Table, null);

    private static int FocusMarkStyle(ResolvedTheme theme) => theme.StyleOf(WidgetTree.FocusMark, null);

    private static int ChartStyle(ResolvedTheme theme) => theme.StyleOf(WidgetTree.LineChart, null);

    /// <summary>Every font the library holds, by ID, in the order it registered them.</summary>
    private static string[] Ids(FontLibrary fonts)
    {
        var ids = new string[fonts.Count];
        for (var font = 0; font < ids.Length; font++)
        {
            ids[font] = fonts.Registered(font).Id.ToString();
        }

        return ids;
    }

    private static LoadedPacks Loaded(bool withTheMod) => new(withTheMod);

    /// <summary>The committed packs, loaded, with everything a test reads the look and the wording back by.</summary>
    private sealed class LoadedPacks : IDisposable
    {
        private readonly JsonLinesLog _log = new(Stream.Null, world: 0, LogLevel.Information);
        private readonly PackSet _packs;

        internal LoadedPacks(bool withTheMod)
        {
            _packs = PackSet.Open(withTheMod ? [Base, Mod] : ImmutableArray.Create(Base));
            Assert.That(_packs.Errors, Is.Empty);
            var themes = new ThemeLibrary();
            Texts = new TextLibrary(_log.CreateLogger("engine:text"));
            var load = ContentLoad.Of(
                _packs,
                ModuleDefTypes.Of(new ThemeModule()),
                new RuleValueCatalogue([]),
                themes.Load,
                Texts.Load);
            Assert.That(load.Errors, Is.Empty);
            Fonts = new FontLibrary(BoxFontFile.Read, LargestFontBytes, _log.CreateLogger("engine:text"));
            Theme = themes.Resolve(new NamespacedId(PlainTheme));
            Content = new PresentationContent(themes, Fonts, _packs.Lookup, NoIconIsAsked);
        }

        internal TextLibrary Texts { get; }

        internal FontLibrary Fonts { get; }

        internal ResolvedTheme Theme { get; }

        internal PresentationContent Content { get; }

        public void Dispose()
        {
            _packs.Dispose();
            _log.Dispose();
        }

        /// <summary>The wording of the patched text in that language, as a widget would read it.</summary>
        internal string Wording(string language)
        {
            Texts.Choose(language);
            var into = new char[256];
            return new string(into.AsSpan(0, Texts.Fill(Texts.NumberOf(new NamespacedId(PlainLine)), into)));
        }

        // Nothing here resolves a style's icon: these tests read colours, fonts and wordings back, and a
        // texture needs a renderer, which the pictures beside these tests draw through.
        private static ArtTexture NoIconIsAsked(NamespacedId icon) =>
            throw new InvalidOperationException($"No texture should have been asked for, and '{icon}' was.");

        private static string Base =>
            Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-themes-base");

        private static string Mod =>
            Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-themes-mod");
    }
}
