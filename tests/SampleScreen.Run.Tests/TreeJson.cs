// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Text.Json;
using Economicon.UI;
using NUnit.Framework;

namespace SampleScreen.Run.Tests;

/// <summary>
/// The sample's screen as the control API answers it: one copy of the widget tree, written as JSON and read
/// back, so a test reads exactly the fields an agent driving the screen reads and never the tree's own
/// objects.
/// </summary>
internal static class TreeJson
{
    /// <summary>The frame number a copy is taken at; nothing these tests read depends on which.</summary>
    internal const long Frame = 1;

    /// <summary>The widest a test draws this screen, which sizes the room its chart's series need.</summary>
    private const int WidestFrame = 1920;

    /// <summary>Room for everything one frame of this screen writes, sized as generously as a test needs.</summary>
    internal static UiDrawList ADrawList() =>
        new(new DrawQuad[256],
            new DrawGlyphRun[256],
            new LaidOutGlyph[256 * TableWidget.CharactersPerCell],
            new DrawPolyline[4],
            new Vector2[4 * WidestFrame]);

    /// <summary>One copy of <paramref name="tree"/>, as the JSON <c>ui:tree</c> answers with.</summary>
    internal static JsonDocument Of(WidgetTree tree) => Of(tree, Frame);

    /// <summary>
    /// The same, taken at <paramref name="frame"/>: a test that says which frame an effect landed in takes
    /// its copies at the frames it drew, as a run's own serve does.
    /// </summary>
    internal static JsonDocument Of(WidgetTree tree, long frame)
    {
        var copy = new ScreenCopy();
        copy.Take(tree, frame);
        using var written = new MemoryStream();
        ScreenCopyJson.Write(copy, written);
        written.Position = 0;
        return JsonDocument.Parse(written);
    }

    /// <summary>The widget of ID <paramref name="id"/>, or a failure naming the ID the tree has none of.</summary>
    internal static JsonElement WidgetNamed(JsonDocument tree, string id)
    {
        ArgumentNullException.ThrowIfNull(tree);
        foreach (var widget in tree.RootElement.GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return widget;
            }
        }

        Assert.Fail($"The tree holds no widget of ID '{id}'.");
        return default;
    }

    internal static string? Text(JsonElement widget) => widget.GetProperty("text").GetString();

    internal static string? Kind(JsonElement widget) => widget.GetProperty("kind").GetString();

    internal static bool Shown(JsonElement widget) => widget.GetProperty("shown").GetBoolean();

    internal static bool Disabled(JsonElement widget) => widget.GetProperty("disabled").GetBoolean();

    /// <summary>Whether the widget is holding the keyboard.</summary>
    internal static bool Focused(JsonElement widget) => widget.GetProperty("focused").GetBoolean();

    internal static int State(JsonElement widget, string field) =>
        widget.GetProperty("state").GetProperty(field).GetInt32();

    /// <summary>One of the widget kind's own state fields that is a yes or a no, such as a button's press.</summary>
    internal static bool Truth(JsonElement widget, string field) =>
        widget.GetProperty("state").GetProperty(field).GetBoolean();

    internal static string? StateText(JsonElement widget, string field) =>
        widget.GetProperty("state").GetProperty(field).GetString();

    internal static string[] Rows(JsonElement widget) =>
        [.. widget.GetProperty("rows").GetProperty("rows").EnumerateArray()
            .Select(row => row.GetProperty("cells")[0].GetString()!)];

    /// <summary>How many rows the widget shows in all, however few of them the copy holds.</summary>
    internal static int RowTotal(JsonElement widget) =>
        widget.GetProperty("rows").GetProperty("total").GetInt32();

    /// <summary>The row the next copy of the widget's rows starts at, or null at its last row.</summary>
    internal static int? NextRow(JsonElement widget)
    {
        var next = widget.GetProperty("rows").GetProperty("next");
        return next.ValueKind == JsonValueKind.Null ? null : next.GetInt32();
    }

    /// <summary>The source's own row numbers the copy holds, in the order the widget shows them.</summary>
    internal static int[] RowNumbers(JsonElement widget) =>
        [.. widget.GetProperty("rows").GetProperty("rows").EnumerateArray()
            .Select(row => row.GetProperty("row").GetInt32())];

    /// <summary>Every cell of one of the rows the copy holds, in column order.</summary>
    internal static string[] Cells(JsonElement widget, int row) =>
        [.. widget.GetProperty("rows").GetProperty("rows")[row].GetProperty("cells")
            .EnumerateArray().Select(cell => cell.GetString()!)];
}
