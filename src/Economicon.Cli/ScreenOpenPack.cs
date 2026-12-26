// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The bytes of the pack <c>engine:screen-open-under-load</c> opens its screen from: a manifest and one
/// layout file of a screen, a column, and rows of text widgets under it, as many as the scenario asks for
/// (goal.md of work/m5-layout-files, <c>Performance</c>). Every text widget is bound to a value of
/// <see cref="ScreenOpenView"/>, as the readouts of a game's own screen are. Every widget says how wide and how high it is, so
/// the screen a frame draws is a screen a player would see and not a stack of lines of no height.
/// </summary>
/// <remarks>
/// The same bytes on every machine and in every process: the file is generated from the widget count alone,
/// with no clock, no randomness and invariant formatting, so a pass measures the screen the budget was set on
/// (.claude/rules/determinism.md).
/// </remarks>
internal static class ScreenOpenPack
{
    /// <summary>The pack the screen and its widgets belong to.</summary>
    public const string PackId = "screenopenpack";

    /// <summary>The widgets one row of the screen holds, side by side.</summary>
    public const int WidgetsPerRow = 20;

    /// <summary>How wide each text widget of the screen is, in logical units.</summary>
    public const int WidgetWidth = 120;

    /// <summary>How high each text widget and each row of the screen is, in logical units.</summary>
    public const int WidgetHeight = 20;

    // The letters one widget shows: a count, which is the shape a readout on a real screen has.
    private const int CharactersPerWidget = 5;

    // Any version of the game: the pack is a layout and nothing of the simulation.
    private const string EveryGameVersion = "(,)";

    // No byte-order mark and line feeds throughout, so the pack is the same bytes everywhere and the bytes on
    // the disk can be compared with the bytes the load would write (ContentReadPack).
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>The <c>pack:name</c> of the screen the layout file declares.</summary>
    public static string Screen => $"{PackId}:main";

    /// <summary>The glyphs the whole screen shows, which is what a draw list for it has to hold.</summary>
    public static int GlyphsOf(int widgets) => widgets * CharactersPerWidget;

    /// <summary>The pack's files, each at its path under the pack's folder.</summary>
    /// <param name="widgets">The widget defs the layout file declares, the column and the rows included.</param>
    public static ImmutableArray<(string Path, byte[] Bytes)> Files(int widgets) =>
    [
        (PackManifest.FileName, Utf8.GetBytes(Manifest())),
        (Path.Combine("defs", "screens.json"), Utf8.GetBytes(Layout(widgets))),
    ];

    private static string Manifest() =>
        $"{{\n  \"id\": \"{PackId}\",\n  \"version\": \"1.0.0\",\n"
        + $"  \"gameVersions\": \"{EveryGameVersion}\",\n"
        + "  \"dependencies\": [],\n  \"carriesCode\": false\n}\n";

    // The screen, the column that holds it all, and rows of WidgetsPerRow text widgets until the file has
    // declared the widgets asked for: a tree three levels deep, which is the shape a panel of readouts has.
    // The rows are written first because the column is as high as all of them together, and a container is
    // the height its own file asks for and not the height of what it holds (WidgetLayout).
    private static string Layout(int widgets)
    {
        var rows = new StringBuilder();
        var declared = 1;
        var row = 0;
        while (declared < widgets)
        {
            var name = Name("row", row);
            Widget(rows, name, "engine:row", "body", WidgetsPerRow * WidgetWidth, WidgetHeight, null);
            declared++;
            for (var cell = 0; cell < WidgetsPerRow && declared < widgets; cell++)
            {
                Widget(
                    rows,
                    Name("cell", (row * WidgetsPerRow) + cell),
                    "engine:text",
                    name,
                    WidgetWidth,
                    WidgetHeight,
                    ScreenOpenView.Names[cell % ScreenOpenView.Names.Length]);
                declared++;
            }

            row++;
        }

        var file = new StringBuilder("[\n  { \"type\": \"engine:screen\", \"id\": \"")
            .Append(Screen)
            .Append("\", \"view\": \"")
            .Append(ScreenOpenView.Id)
            .Append("\" },\n");
        Widget(file, "body", "engine:column", null, WidgetsPerRow * WidgetWidth, row * WidgetHeight, null);
        file.Append(rows);

        // The comma and the line feed after the last widget, which closes the file instead.
        file.Length -= 2;
        return file.Append("\n]\n").ToString();
    }

    private static void Widget(
        StringBuilder file, string name, string kind, string? holder, int width, int height, string? shows)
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

        if (shows is not null)
        {
            file.Append(", \"binding\": \"").Append(shows).Append('"');
        }

        file.Append(", \"width\": { \"pixels\": ")
            .Append(Whole(width))
            .Append(" }, \"height\": { \"pixels\": ")
            .Append(Whole(height))
            .Append(" } },\n");
    }

    private static string Name(string kind, int at) =>
        string.Create(CultureInfo.InvariantCulture, $"{kind}-{at:00000}");

    private static string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);
}
