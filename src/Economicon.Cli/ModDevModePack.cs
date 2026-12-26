// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Economicon.Content;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// The bytes of the unpacked pack the <c>mod-dev-mode</c> scene runs its screen out of, and that its edits
/// save over: a manifest, one layout file, one theme file and one text file, which are the three kinds of
/// file mod-development mode reloads live (work/m5-mod-dev-mode/goal.md, <i>Screens, themes and text reload
/// live</i>). Every one of them is parameterised by the one thing an edit changes, so a save is the whole
/// file written again, as a modder's editor writes it.
/// </summary>
/// <remarks>
/// <para>
/// A pack of the scene's own rather than a copy of one the repo ships, for the same reason the other bench
/// scenes write their own (<see cref="ScreenOpenPack"/>): a pass saves over these files, and nothing
/// committed may be saved over. It is shaped like the sample screen - a panel of readouts, a theme of its
/// own and its own wording - and it is the sample screen's own size.
/// </para>
/// <para>
/// The same bytes on every machine and in every process: each file is generated from its one parameter, with
/// no clock, no randomness and invariant formatting, so a pass measures the screen the budget was set on
/// (.claude/rules/determinism.md).
/// </para>
/// </remarks>
internal static class ModDevModePack
{
    /// <summary>The pack the screen, the theme and the wording belong to.</summary>
    public const string PackId = "moddevpack";

    /// <summary>The readout widgets the panel holds, which is what a reload builds again.</summary>
    public const int Readouts = 16;

    /// <summary>
    /// How wide the panel and every widget in it is, in logical units: the width the engine's own tools lay
    /// their panel out at, so the screen covers the window as a game's own screen does.
    /// </summary>
    public const int WidgetWidth = 2_540;

    /// <summary>How high each widget of the screen is, in logical units.</summary>
    public const int WidgetHeight = 20;

    /// <summary>The characters one widget of the screen shows at most.</summary>
    public const int CharactersPerWidget = 48;

    // Any version of the game: the pack is a screen, a look and a wording, and nothing of the simulation.
    private const string EveryGameVersion = "(,)";

    // No byte-order mark and line feeds throughout, so the pack is the same bytes everywhere and the bytes on
    // the disk can be compared with the bytes the load would write (ScreenOpenPack).
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>The <c>pack:name</c> of the screen the layout file declares.</summary>
    public static string Screen => $"{PackId}:main";

    /// <summary>The <c>pack:name</c> of the theme the theme file declares.</summary>
    public static string Theme => $"{PackId}:plain";

    /// <summary>The <c>pack:name</c> of the wording the text file words and the layout's widget says.</summary>
    public static string Wording => $"{PackId}:line";

    /// <summary>The widget the whole screen sits in, which the theme file gives its background.</summary>
    public static string Panel => $"{PackId}:panel";

    /// <summary>The widget of the layout file whose own text an edit of that file changes.</summary>
    public static string Label => $"{PackId}:label";

    /// <summary>The widget of the layout file that says <see cref="Wording"/> rather than a text of its own.</summary>
    public static string Said => $"{PackId}:said";

    /// <summary>Where the layout file sits under the pack's folder, which is what a layout edit saves over.</summary>
    public static string LayoutFile => Path.Combine("defs", "screens.json");

    /// <summary>Where the theme file sits under the pack's folder, which is what a theme edit saves over.</summary>
    public static string ThemeFile => Path.Combine("defs", "looks.json");

    /// <summary>Where the text file sits under the pack's folder, which is what a text edit saves over.</summary>
    public static string TextFile => Path.Combine("defs", "texts.json");

    /// <summary>The widget defs the layout file declares, the panel and the two edited widgets among them.</summary>
    public static int Widgets => Readouts + 3;

    /// <summary>
    /// The widgets a tree showing the screen holds: the file's own, and the root every tree has beside them.
    /// </summary>
    public static int WidgetsOnTheTree => Widgets + 1;

    /// <summary>The glyphs the whole screen shows, which is what a draw list for it has to hold.</summary>
    public static int Glyphs => WidgetsOnTheTree * CharactersPerWidget;

    /// <summary>
    /// The pack's files as a pass first writes them, each at its path under the pack's folder.
    /// </summary>
    /// <param name="label">What the layout file gives its own label widget to say.</param>
    /// <param name="colour">The panel background the theme file writes.</param>
    /// <param name="wording">What the text file words <see cref="Wording"/> as.</param>
    public static ImmutableArray<(string Path, byte[] Bytes)> Files(
        string label, Rgba colour, string wording) =>
    [
        (PackManifest.FileName, Utf8.GetBytes(Manifest())),
        (LayoutFile, Layout(label)),
        (ThemeFile, Looks(colour)),
        (TextFile, Texts(wording)),
    ];

    /// <summary>The layout file with its label widget saying <paramref name="label"/>.</summary>
    public static byte[] Layout(string label)
    {
        var file = new StringBuilder("[\n  { \"type\": \"engine:screen\", \"id\": \"")
            .Append(Screen)
            .Append("\", \"view\": \"")
            .Append(ModDevModeView.Id)
            .Append("\" },\n");
        Widget(file, "panel", "engine:column", null, WidgetHeight * Widgets, text: null, says: null, shows: null);
        Widget(file, "label", "engine:text", "panel", WidgetHeight, label, says: null, shows: null);
        Widget(file, "said", "engine:text", "panel", WidgetHeight, text: null, Wording, shows: null);
        for (var readout = 0; readout < Readouts; readout++)
        {
            Widget(
                file,
                Name("readout", readout),
                "engine:text",
                "panel",
                WidgetHeight,
                text: null,
                says: null,
                ModDevModeView.Names[readout % ModDevModeView.Names.Length]);
        }

        // The comma and the line feed after the last widget, which closes the file instead.
        file.Length -= 2;
        return Utf8.GetBytes(file.Append("\n]\n").ToString());
    }

    /// <summary>The theme file with the panel's background written as <paramref name="colour"/>.</summary>
    public static byte[] Looks(Rgba colour) => Utf8.GetBytes($$"""
        [
          { "type": "engine:ui-theme", "id": "{{Theme}}" },
          {
            "type": "engine:ui-style",
            "id": "{{PackId}}:plain-column",
            "theme": "{{Theme}}",
            "widget": "engine:column",
            "background": "{{Hex(colour)}}",
            "surface": "#1e252b",
            "foreground": "#d6dde3",
            "fontSize": { "pixels": 8 }
          },
          {
            "type": "engine:ui-style",
            "id": "{{PackId}}:plain-text",
            "theme": "{{Theme}}",
            "widget": "engine:text",
            "background": "{{Hex(colour)}}",
            "surface": "#1e252b",
            "foreground": "#d6dde3",
            "fontSize": { "pixels": 8 }
          }
        ]

        """);

    /// <summary>The text file wording <see cref="Wording"/> as <paramref name="wording"/>.</summary>
    public static byte[] Texts(string wording) => Utf8.GetBytes($$"""
        [
          { "type": "engine:ui-language", "id": "{{PackId}}:english", "code": "en", "isDefault": true },
          {
            "type": "engine:ui-text",
            "id": "{{PackId}}:line.en",
            "text": "{{Wording}}",
            "language": "en",
            "value": "{{wording}}"
          }
        ]

        """);

    private static string Manifest() =>
        $"{{\n  \"id\": \"{PackId}\",\n  \"version\": \"1.0.0\",\n"
        + $"  \"gameVersions\": \"{EveryGameVersion}\",\n"
        + "  \"dependencies\": [],\n  \"carriesCode\": false\n}\n";

    private static void Widget(
        StringBuilder file,
        string name,
        string kind,
        string? holder,
        int height,
        string? text,
        string? says,
        string? shows)
    {
        file.Append("  { \"type\": \"engine:widget\", \"id\": \"")
            .Append(PackId)
            .Append(':')
            .Append(name)
            .Append("\", \"screen\": \"")
            .Append(Screen)
            .Append("\", \"kind\": \"")
            .Append(kind)
            .Append('"');
        if (holder is not null)
        {
            file.Append(", \"holder\": \"").Append(PackId).Append(':').Append(holder).Append('"');
        }

        if (text is not null)
        {
            file.Append(", \"text\": \"").Append(text).Append('"');
        }

        if (says is not null)
        {
            file.Append(", \"says\": \"").Append(says).Append('"');
        }

        if (shows is not null)
        {
            file.Append(", \"binding\": \"").Append(shows).Append('"');
        }

        file.Append(", \"width\": { \"pixels\": ")
            .Append(Whole(WidgetWidth))
            .Append(" }, \"height\": { \"pixels\": ")
            .Append(Whole(height))
            .Append(" } },\n");
    }

    private static string Hex(Rgba colour) =>
        FormattableString.Invariant($"#{colour.Red:x2}{colour.Green:x2}{colour.Blue:x2}");

    private static string Name(string kind, int at) =>
        string.Create(CultureInfo.InvariantCulture, $"{kind}-{at:00000}");

    private static string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);
}
