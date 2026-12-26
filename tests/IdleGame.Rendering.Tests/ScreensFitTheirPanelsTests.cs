// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// Every widget of the pack's screens lies wholly inside the widget that holds it: one that runs over the
/// edge is cut off there, so a player would see a sliver of a button and not what it says.
/// </summary>
/// <remarks>Each test opens a GPU device, so the fixture runs on its own.</remarks>
[TestFixture]
[NonParallelizable]
public class ScreensFitTheirPanelsTests
{
    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveTheSaves() => _saves.Dispose();

    [TestCase("idle.screens:workshops")]
    [TestCase("idle.screens:market")]
    [TestCase("idle.screens:upgrades")]
    [TestCase("idle.screens:yard")]
    [TestCase("idle.screens:settings")]
    public void Run_OfAScreen_DrawsEveryWidgetInsideTheOneThatHoldsIt(string screen)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "2", "--size", "480x700", "--screen", screen, "--saves", _saves.Folder, "--player-folder", _saves.Player],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var widgets = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets")
            .EnumerateArray().ToArray();
        var cutOff = widgets
            .Where(widget => widget.GetProperty("parent").GetInt32() >= 0)
            .Where(widget => !Holds(widgets[widget.GetProperty("parent").GetInt32()], widget))
            .Select(widget => widget.GetProperty("id").GetString());

        Assert.Multiple(() =>
        {
            Assert.That(widgets, Has.Length.GreaterThan(1), "the screen holds nothing but its root");
            Assert.That(cutOff, Is.Empty, "the widgets that run over the edge of what holds them");
        });
    }

    private static bool Holds(JsonElement holder, JsonElement held)
    {
        var (left, top, right, bottom) = EdgesOf(holder);
        var (heldLeft, heldTop, heldRight, heldBottom) = EdgesOf(held);
        return heldLeft >= left && heldTop >= top && heldRight <= right && heldBottom <= bottom;
    }

    private static (int Left, int Top, int Right, int Bottom) EdgesOf(JsonElement widget)
    {
        var bounds = widget.GetProperty("bounds");
        var left = bounds.GetProperty("x").GetInt32();
        var top = bounds.GetProperty("y").GetInt32();
        return (
            left, top, left + bounds.GetProperty("width").GetInt32(), top + bounds.GetProperty("height").GetInt32());
    }
}
