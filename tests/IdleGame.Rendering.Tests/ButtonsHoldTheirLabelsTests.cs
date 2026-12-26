// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// Every button of every screen holds its whole label inside its own box, at each interface size a player
/// may start the game at. A label wider than the box it is drawn in runs over the button's edge or wraps
/// onto a line the button has no room for, which is what the goal's recording showed of the Workshops button
/// (work/idle-game-polish/goal.md, <i>Readable at a glance</i>). The tree says so per button, so this reads
/// the screen rather than the picture.
/// </summary>
/// <remarks>Each test opens a GPU device, so the fixture runs on its own.</remarks>
[TestFixture]
[NonParallelizable]
public sealed partial class ButtonsHoldTheirLabelsTests
{
    /// <summary>The panel every screen of the pack is written at, in logical units.</summary>
    private const int PanelWidth = 420;

    private const int PanelHeight = 620;

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveTheSaves() => _saves.Dispose();

    [TestCase("idle.screens:workshops", 50)]
    [TestCase("idle.screens:workshops", 100)]
    [TestCase("idle.screens:workshops", 200)]
    [TestCase("idle.screens:workshops", 300)]
    [TestCase("idle.screens:market", 50)]
    [TestCase("idle.screens:market", 100)]
    [TestCase("idle.screens:market", 200)]
    [TestCase("idle.screens:market", 300)]
    [TestCase("idle.screens:upgrades", 50)]
    [TestCase("idle.screens:upgrades", 100)]
    [TestCase("idle.screens:upgrades", 200)]
    [TestCase("idle.screens:upgrades", 300)]
    [TestCase("idle.screens:settings", 50)]
    [TestCase("idle.screens:settings", 100)]
    [TestCase("idle.screens:settings", 200)]
    [TestCase("idle.screens:settings", 300)]
    public void Start_AtAnInterfaceSize_DrawsEveryButtonsWholeLabelInsideIt(string screen, int percent)
    {
        this.WriteTheInterfaceSize(percent);

        var widgets = ButtonsOf(this.Reported(screen, [], percent));

        Assert.Multiple(() =>
        {
            Assert.That(widgets, Is.Not.Empty, "the buttons the screen holds");
            Assert.That(CutOff(widgets), Is.Empty, "the buttons whose label does not fit inside them");
        });
    }

    /// <summary>
    /// The same of the screen the data mod restyles, loaded as a player who installed that mod has it: a
    /// mod's own look sets the face, the ink and the padding its buttons are drawn by.
    /// </summary>
    [TestCase(100)]
    [TestCase(300)]
    public void Start_WithTheDataModAtAnInterfaceSize_DrawsEveryButtonsWholeLabelInsideIt(int percent)
    {
        this.WriteTheInterfaceSize(percent);

        var widgets = ButtonsOf(this.Reported("idle.screens:market", TheDataMod, percent));

        Assert.Multiple(() =>
        {
            Assert.That(widgets, Is.Not.Empty, "the buttons the screen holds");
            Assert.That(CutOff(widgets), Is.Empty, "the buttons whose label does not fit inside them");
        });
    }

    private static JsonElement[] ButtonsOf(string reported)
    {
        using var json = JsonDocument.Parse(reported);
        return json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets")
            .EnumerateArray()
            .Where(widget => widget.GetProperty("state").TryGetProperty("labelFits", out _))
            .Select(widget => widget.Clone())
            .ToArray();
    }

    private static IEnumerable<string> CutOff(IEnumerable<JsonElement> buttons) =>
        buttons
            .Where(button => !button.GetProperty("state").GetProperty("labelFits").GetBoolean())
            .Select(button => $"{button.GetProperty("id")}: '{button.GetProperty("text")}'");

    // The window that holds the whole panel at that size and no more, as the scale fixture builds it: every
    // percentage named here divides the panel exactly, so the layout loses no pixel to rounding.
    private static (int Width, int Height) AWindowThatHoldsThePanel(int percent) =>
        (PanelWidth * percent / 100, PanelHeight * percent / 100);

    private string Reported(string screen, ImmutableArray<string> mods, int percent)
    {
        var (width, height) = AWindowThatHoldsThePanel(percent);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            [
                "--ticks", "2",
                "--size", $"{width}x{height}",
                "--screen", screen,
                "--saves", _saves.Folder,
                "--player-folder", _saves.Player,
                .. mods.SelectMany(mod => new[] { "--mod", mod }),
            ],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        return output.ToString();
    }

    // The settings file the run reads at start-up, so the size is the one a player already chose.
    private void WriteTheInterfaceSize(int percent)
    {
        Directory.CreateDirectory(_saves.Player);
        File.WriteAllText(
            Path.Combine(_saves.Player, "settings.json"),
            $$"""
            {
              "formatVersion": 1,
              "settings": {
                "economicon:interface-scale": {{percent.ToString(CultureInfo.InvariantCulture)}}
              }
            }

            """);
    }
}
