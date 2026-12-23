// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The themes the widget tests are drawn in: a pack of style defs, written to a folder and loaded through
/// the content loader the way a game's own pack is, so what a test styles a widget with is what a modder's
/// pack would. Nothing here styles a widget past the public loading path.
/// </summary>
internal static class Themes
{
    /// <summary>The theme the written styles belong to.</summary>
    internal const string Theme = "testpack.themes:test";

    /// <summary>Loads a pack of the styles given and resolves the theme they belong to.</summary>
    internal static ResolvedTheme Resolved(params string[] styles)
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();
        var load = ThemePacks.Written(themes, folder, Defs(styles));
        Assert.That(load.Errors, Is.Empty, "the styles a test writes are loaded as a pack's own are");
        return themes.Resolve(new NamespacedId(Theme));
    }

    /// <summary>
    /// One style def of that widget kind, setting the fields given as a def file writes them, under the
    /// style class where one is named.
    /// </summary>
    internal static string Style(NamespacedId widget, string fields, string? styleClass = null)
    {
        var named = styleClass is null ? string.Empty : $", \"styleClass\": \"{styleClass}\"";
        return $$"""
              {
                "type": "engine:ui-style",
                "id": "{{IdOf(widget, styleClass)}}",
                "theme": "{{Theme}}",
                "widget": "{{widget}}"{{named}},
                {{fields}}
              }
            """;
    }

    private static string IdOf(NamespacedId widget, string? styleClass) =>
        $"{ThemePacks.Pack}:{widget.ToString().Replace(':', '-')}{(styleClass is null ? "" : "-" + styleClass)}";

    private static string Defs(string[] styles) => $$"""
        [
          { "type": "engine:ui-theme", "id": "{{Theme}}" },
        {{string.Join(",\n", styles)}}
        ]
        """;
}
