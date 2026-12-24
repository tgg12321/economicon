// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A theme's fonts and icons read back from their JSON, so an agent checking its own work sees which font
/// number and which icon texture every style came out with (goal work/m5-themes-text, *Visibility*). A
/// texture that reached the GPU is read back the same way in
/// <c>Economicon.Host.Tests.GameHostTests.ThemedIcon_InAHostGivenItsPacksAsTheArtSource_LoadsByItsIdAndReachesTheGpu</c>,
/// where a renderer exists to load one.
/// </summary>
public class ThemeArtJsonTests
{
    private const string Body = "testpack.themes:body";

    private const string ATableAndAColumn = """
        [
          { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-table",
            "theme": "testpack.themes:plain",
            "widget": "engine:table",
            "font": "testpack.themes:body"
          },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-column",
            "theme": "testpack.themes:plain",
            "widget": "engine:column",
            "gap": { "pixels": 6 }
          }
        ]
        """;

    [Test]
    public void Write_AStyleNamingAFont_SaysTheIdItNamedAndTheNumberItResolvedTo()
    {
        var written = Written(registerTheFont: true);

        var table = Styled(written, "engine:table").GetProperty("font");
        Assert.Multiple(() =>
        {
            Assert.That(written.RootElement.GetProperty("theme").GetString(), Is.EqualTo("testpack.themes:plain"));
            Assert.That(table.GetProperty("id").GetString(), Is.EqualTo(Body));
            Assert.That(table.GetProperty("number").GetInt32(), Is.Zero, "the first font registered");
        });
    }

    [Test]
    public void Write_AStyleNamingAFontNothingRegistered_SaysTheIdItNamedAndNoNumber()
    {
        var written = Written(registerTheFont: false);

        var table = Styled(written, "engine:table").GetProperty("font");
        Assert.Multiple(() =>
        {
            Assert.That(table.GetProperty("id").GetString(), Is.EqualTo(Body));
            Assert.That(table.GetProperty("number").GetInt32(), Is.EqualTo(PackFontResult.NoFont));
        });
    }

    [Test]
    public void Write_AStyleNamingNeitherAFontNorAnIcon_HasBothFieldsAndEmptyValues()
    {
        var written = Written(registerTheFont: true);

        var column = Styled(written, "engine:column");
        Assert.Multiple(() =>
        {
            Assert.That(column.GetProperty("font").GetProperty("id").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                column.GetProperty("font").GetProperty("number").GetInt32(),
                Is.EqualTo(PackFontResult.NoFont));
            Assert.That(column.GetProperty("icon").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    private static JsonDocument Written(bool registerTheFont)
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var folder = TestFolder.Create();
        using var packs = ThemePacks.Open(folder, ATableAndAColumn);
        var themes = new ThemeLibrary();
        Assert.That(ThemePacks.Loaded(themes, packs).Errors, Is.Empty);
        var files = new FontFiles();
        var fonts = new FontLibrary(files.Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));
        if (registerTheFont)
        {
            fonts.Register(new NamespacedId(Body), files.Of(new BoxFontFace()));
        }

        var theme = themes.Resolve(new NamespacedId("testpack.themes:plain"));
        var art = ThemeArt.Of(theme, fonts, packs.Lookup, NoIconIsAsked, []);
        using var output = new MemoryStream();

        ThemeArtJson.Write(theme, art, output);

        return JsonDocument.Parse(output.ToArray());
    }

    private static JsonElement Styled(JsonDocument written, string widget) =>
        written.RootElement.GetProperty("styles").EnumerateArray().Single(
            style => string.Equals(style.GetProperty("widget").GetString(), widget, StringComparison.Ordinal));

    // This theme names no icon, so being asked for a texture would be a failure of the lookup.
    private static ArtTexture NoIconIsAsked(NamespacedId icon) =>
        throw new InvalidOperationException($"No texture should have been asked for, and '{icon}' was.");
}
