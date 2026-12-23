// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    /// <summary>The theme the committed pack holds, whose table style names a font and an icon.</summary>
    private const string PlainTheme = "testpack.themes:plain";

    private const string ThemesFont = "testpack.themes:body";

    private const string ThemesIcon = "testpack.themes:icon";

    /// <summary>
    /// A themed icon in a hosted game (goal work/m5-themes-text, T5): the host is given its packs as the
    /// renderer's art source, so the icon a style names is loaded by its ID through that source and arrives
    /// on the GPU, where before a hosted game could only throw. The theme is loaded, resolved and looked up
    /// the way a game's own host does it, from the committed pack beside these tests.
    /// </summary>
    [Test]
    public void ThemedIcon_InAHostGivenItsPacksAsTheArtSource_LoadsByItsIdAndReachesTheGpu()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(ThemePack);
        Assert.That(packs.Errors, Is.Empty);
        var themes = new ThemeLibrary();
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(new ThemeModule()), new RuleValueCatalogue([]), themes.Load);
        Assert.That(load.Errors, Is.Empty);
        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, log.CreateLogger("engine:text"));
        Assert.That(fonts.RegisterFromPacks(packs.Lookup, new NamespacedId(ThemesFont)).Ok, Is.True);
        var theme = themes.Resolve(new NamespacedId(PlainTheme));
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            32,
            art: new PackArt(packs.Lookup).Open);
        var faults = new List<ContentError>();
        ThemeArt? art = null;

        // The renderer a hosted game draws with is the one its view is handed, so the lookup happens where a
        // game's own view would do it: when the theme it draws with changes.
        host.OpenView(
            new NamespacedId("testpack.themes:icon-view"),
            frame => art ??= ThemeArt.Of(theme, fonts, packs.Lookup, frame.Renderer.LoadTexture, faults));
        var table = theme.StyleOf(WidgetTree.Table, null);
        var report = DrawUntilTheIconIsThere(host, () => art, table);
        Assert.Multiple(() =>
        {
            Assert.That(faults, Is.Empty, "the pack holds the picture and the font the style names");
            Assert.That(report.TexturesFailed, Is.Zero);
            Assert.That(art!.IconOf(table), Is.Not.Null);
            Assert.That(art.IconOf(table)!.Id, Is.EqualTo(new NamespacedId(ThemesIcon)));
            Assert.That(art.IconOf(table)!.Failure, Is.Null, "nothing refused to read the picture");
            Assert.That(art.IconOf(table)!.IsReady, Is.True, "its pixels reached the GPU");

            // The file itself is read into a face by the font tests, which hold the reader that reads the
            // committed box font; here the font's ID resolving to the number it was registered under is
            // what says a hosted game reaches the font the theme names.
            Assert.That(art.FontOf(table), Is.Not.EqualTo(PackFontResult.NoFont));

            // And the same, read back as an agent reads it, with no window to look at.
            var written = Styled(TheArtAsJson(theme, art), table);
            Assert.That(written.GetProperty("icon").GetProperty("id").GetString(), Is.EqualTo(ThemesIcon));
            Assert.That(written.GetProperty("icon").GetProperty("ready").GetBoolean(), Is.True);
            Assert.That(
                written.GetProperty("icon").GetProperty("failure").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(written.GetProperty("font").GetProperty("id").GetString(), Is.EqualTo(ThemesFont));
        });
    }

    private static JsonDocument TheArtAsJson(ResolvedTheme theme, ThemeArt art)
    {
        using var output = new MemoryStream();
        ThemeArtJson.Write(theme, art, output);
        return JsonDocument.Parse(output.ToArray());
    }

    private static JsonElement Styled(JsonDocument written, int style) =>
        written.RootElement.GetProperty("styles").EnumerateArray().Single(
            each => each.GetProperty("style").GetInt32() == style);

    private static Rgba BehindTheIcon => new(32, 64, 128, 255);

    private static ImmutableArray<string> ThemePack =>
        [Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-themes-base")];

    private static FrameReport DrawUntilTheIconIsThere(GameHost host, Func<ThemeArt?> art, int style)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        FrameReport report;
        do
        {
            report = host.NextFrame(BehindTheIcon);
        }
        while (art()?.IconOf(style) is not { IsReady: true }
            && report.TexturesFailed == 0
            && waited.Elapsed < LongestUploadWait);

        return report;
    }
}
