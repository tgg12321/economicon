// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;

namespace Economicon.UI.Tests;

/// <summary>
/// The pack files the reload tests write and then save over, as a modder's editor saves them: one theme with
/// one colour worth looking at, and the same wordings with one of them changed. Written out rather than taken
/// from a committed pack, because a test here saves the file again and must not touch what is committed.
/// </summary>
internal static class ReloadDefs
{
    /// <summary>What the second language words the line, which no test here saves over.</summary>
    internal const string SecondWording = "xyz";

    /// <summary>The themes with the table's background written as <paramref name="colour"/>.</summary>
    internal static string ThemesColoured(Rgba colour) =>
        ThemesWithABackgroundOf(
            FormattableString.Invariant($"#{colour.Red:x2}{colour.Green:x2}{colour.Blue:x2}"));

    /// <summary>
    /// The same themes with the background written out as it stands, so a test can save a value that is no
    /// colour and see what the load makes of it.
    /// </summary>
    internal static string ThemesWithABackgroundOf(string background) => $$"""
        [
          { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-table",
            "theme": "testpack.themes:plain",
            "widget": "engine:table",
            "background": "{{background}}",
            "font": "testpack.themes:body",
            "fontSize": { "pixels": 16 }
          }
        ]
        """;

    /// <summary>
    /// The same styles under a theme of another ID, which is what saving the theme in use away looks like.
    /// </summary>
    internal static string ThemesUnderAnotherId => """
        [
          { "type": "engine:ui-theme", "id": "testpack.themes:renamed" },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-table",
            "theme": "testpack.themes:renamed",
            "widget": "engine:table",
            "background": "#101820",
            "font": "testpack.themes:body",
            "fontSize": { "pixels": 16 }
          }
        ]
        """;

    /// <summary>
    /// The same themes with the table styled with an icon no pack holds, which is a read the theme stage
    /// passes and resolving the look refuses: the last thing a read does before it prepares the wording.
    /// </summary>
    internal static string ThemesNamingAnIconNothingHolds => """
        [
          { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-table",
            "theme": "testpack.themes:plain",
            "widget": "engine:table",
            "background": "#101820",
            "font": "testpack.themes:body",
            "icon": "testpack.themes:no-pack-holds-this",
            "fontSize": { "pixels": 16 }
          }
        ]
        """;

    /// <summary>
    /// A second pack's style for the same slot the first pack's styles that table: whichever of the two is
    /// read last settles the slot, so this colour is on screen only when that pack is read last.
    /// </summary>
    internal static string ModThemesColoured(Rgba colour) => $$"""
        [
          {
            "type": "engine:ui-style",
            "id": "testpack.themes-mod:plain-table",
            "theme": "testpack.themes:plain",
            "widget": "engine:table",
            "background": "{{FormattableString.Invariant($"#{colour.Red:x2}{colour.Green:x2}{colour.Blue:x2}")}}",
            "font": "testpack.themes:body",
            "fontSize": { "pixels": 16 }
          }
        ]
        """;

    /// <summary>The two languages of <see cref="SwitchDefs.Texts"/> with the line reworded in the first.</summary>
    internal static string TextsWording(string wording) => $$"""
        [
          { "type": "engine:ui-language", "id": "testpack.themes:english", "code": "en", "isDefault": true },
          { "type": "engine:ui-language", "id": "testpack.themes:second", "code": "xx", "isDefault": false },
          {
            "type": "engine:ui-text",
            "id": "testpack.themes:line.en",
            "text": "testpack.themes:line",
            "language": "en",
            "value": "{{wording}}"
          },
          {
            "type": "engine:ui-text",
            "id": "testpack.themes:line.xx",
            "text": "testpack.themes:line",
            "language": "xx",
            "value": "{{SecondWording}}"
          }
        ]
        """;

    /// <summary>
    /// The screen a reload test keeps open: a scroll holder with a label too tall to fit in it, so there is
    /// somewhere to be scrolled to, and a field beside it to hold the focus and the typed line. The label
    /// says <paramref name="label"/>, which is the widget a saved layout changes.
    /// </summary>
    internal static string ScreensSaying(string label) => $$"""
        [
          { "type": "engine:screen", "id": "testpack.themes:panel" },
          { "type": "engine:widget", "id": "testpack.themes:scroll",
            "screen": "testpack.themes:panel", "kind": "engine:scroll",
            "width": { "pixels": 80 }, "height": { "pixels": 40 } },
          { "type": "engine:widget", "id": "testpack.themes:label",
            "screen": "testpack.themes:panel", "kind": "engine:text",
            "holder": "testpack.themes:scroll", "text": "{{label}}",
            "width": { "pixels": 80 }, "height": { "pixels": 400 } },
          { "type": "engine:widget", "id": "testpack.themes:entry",
            "screen": "testpack.themes:panel", "kind": "engine:text-field",
            "width": { "pixels": 80 }, "height": { "pixels": 10 } }
        ]
        """;

    /// <summary>
    /// The same screen with the field taken out of it, which is a widget an edit removed: what it was keeping
    /// has nowhere to go back to.
    /// </summary>
    internal static string ScreensWithNoField => """
        [
          { "type": "engine:screen", "id": "testpack.themes:panel" },
          { "type": "engine:widget", "id": "testpack.themes:scroll",
            "screen": "testpack.themes:panel", "kind": "engine:scroll",
            "width": { "pixels": 80 }, "height": { "pixels": 40 } },
          { "type": "engine:widget", "id": "testpack.themes:label",
            "screen": "testpack.themes:panel", "kind": "engine:text",
            "holder": "testpack.themes:scroll", "text": "kept",
            "width": { "pixels": 80 }, "height": { "pixels": 400 } }
        ]
        """;

    /// <summary>
    /// The same screen with a widget of a kind nothing registered, which is the mistake a saved layout makes
    /// that the load refuses: the screens already in use stay in use.
    /// </summary>
    internal static string ScreensNamingAKindNothingHas => """
        [
          { "type": "engine:screen", "id": "testpack.themes:panel" },
          { "type": "engine:widget", "id": "testpack.themes:scroll",
            "screen": "testpack.themes:panel", "kind": "engine:no-such-kind",
            "width": { "pixels": 80 }, "height": { "pixels": 40 } }
        ]
        """;

    /// <summary>
    /// The same widgets under a screen of another ID, which is what saving the open screen away looks like:
    /// there is nothing of that ID left to build again.
    /// </summary>
    internal static string ScreensUnderAnotherId => """
        [
          { "type": "engine:screen", "id": "testpack.themes:renamed-panel" },
          { "type": "engine:widget", "id": "testpack.themes:scroll",
            "screen": "testpack.themes:renamed-panel", "kind": "engine:scroll",
            "width": { "pixels": 80 }, "height": { "pixels": 40 } },
          { "type": "engine:widget", "id": "testpack.themes:label",
            "screen": "testpack.themes:renamed-panel", "kind": "engine:text",
            "holder": "testpack.themes:scroll", "text": "renamed",
            "width": { "pixels": 80 }, "height": { "pixels": 400 } }
        ]
        """;
}
