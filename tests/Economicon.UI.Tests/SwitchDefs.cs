// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// The pack files the switching tests load: two themes a table is styled in, one whose style names a font
/// nothing registers, and two languages whose wordings share no character. Written out rather than taken
/// from the committed pack, because that pack's table names an icon and no test here has a GPU to load one.
/// </summary>
internal static class SwitchDefs
{
    /// <summary>A table styled in two themes, each with a font and a size of its own, and one broken theme.</summary>
    internal const string Themes = """
        [
          { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
          { "type": "engine:ui-theme", "id": "testpack.themes:dark" },
          { "type": "engine:ui-theme", "id": "testpack.themes:broken" },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-table",
            "theme": "testpack.themes:plain",
            "widget": "engine:table",
            "font": "testpack.themes:body",
            "fontSize": { "pixels": 16 }
          },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:dark-table",
            "theme": "testpack.themes:dark",
            "widget": "engine:table",
            "font": "testpack.themes:display",
            "fontSize": { "pixels": 16 }
          },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:broken-table",
            "theme": "testpack.themes:broken",
            "widget": "engine:table",
            "font": "testpack.themes:nothing-registers-this",
            "fontSize": { "pixels": 16 }
          }
        ]
        """;

    /// <summary>Two languages, each wording one text, with no character in common.</summary>
    internal const string Texts = """
        [
          { "type": "engine:ui-language", "id": "testpack.themes:english", "code": "en", "isDefault": true },
          { "type": "engine:ui-language", "id": "testpack.themes:second", "code": "xx", "isDefault": false },
          {
            "type": "engine:ui-text",
            "id": "testpack.themes:line.en",
            "text": "testpack.themes:line",
            "language": "en",
            "value": "abc"
          },
          {
            "type": "engine:ui-text",
            "id": "testpack.themes:line.xx",
            "text": "testpack.themes:line",
            "language": "xx",
            "value": "xyz"
          }
        ]
        """;

    /// <summary>The theme whose style names a font nothing registers, which is what a refused load is about.</summary>
    internal const string Broken = "testpack.themes:broken";

    /// <summary>The two fonts those themes name, in the order they are numbered.</summary>
    internal static (string Id, IFontFace Face)[] Fonts() =>
    [
        (SwitchScene.Body, new BoxFontFace()),
        (SwitchScene.Display, new BoxFontFace(narrowestWidthSixths: 4)),
    ];

    /// <summary>The number the body font is registered under, which the plain theme's table names.</summary>
    internal const int BodyFont = 0;

    /// <summary>The number the display font is registered under, which the dark theme's table names.</summary>
    internal const int DisplayFont = 1;
}
