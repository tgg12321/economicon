// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Economicon.UI;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The whole interface is drawn and can be reached at every size a player may choose, both at a size the
/// settings already held when the game started and at one chosen while it runs. A screen laid out for fewer
/// pixels than the window has leaves everything past them undrawn and unreachable, which is what a player
/// sees as a window cut off at the corner.
/// </summary>
/// <remarks>Each test opens a GPU device, so the fixture runs on its own.</remarks>
[TestFixture]
[NonParallelizable]
public class TheInterfaceAtEverySizeTests
{
    /// <summary>
    /// The panel every screen of the pack is written at, in logical units. A window of this size times the
    /// player's own percentage holds the whole panel and nothing more, so a widget outside such a window was
    /// cut off by the layout and not by a window too small to hold it: the goal asks for every widget that
    /// fits the window, and at this size every one of them does.
    /// </summary>
    private const int PanelWidth = 420;

    private const int PanelHeight = 620;

    /// <summary>The lowest button of the panel but one, which a screen laid out too small leaves outside it.</summary>
    private const string LowInThePanel = "idle.screens:workshops-to-settings";

    /// <summary>The size the running game is moved to, which halved the screen before the fix.</summary>
    private const int TwiceTheSize = 200;

    /// <summary>The field a player types a new size into while the game runs.</summary>
    private const string TheSizeField = "idle.screens:interface-scale-field";

    /// <summary>How long a client's ask is given while frames are drawn for it.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveTheSaves() => _saves.Dispose();

    /// <summary>
    /// Every widget of a screen is laid out inside the window at the size the player chose, over each of the
    /// three screens that holds a table: a column added to one of them is laid out at all four sizes too
    /// (work/idle-game-polish/plan.json, T3).
    /// </summary>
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
    public void Start_AtAnInterfaceSize_LaysTheScreenOutOverTheWholeWindow(string screen, int percent)
    {
        this.WriteTheInterfaceSize(percent);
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
            ],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        var widgets = WidgetsOf(output.ToString());
        var root = PixelsOf(widgets[0]);
        var outside = widgets
            .Where(widget => !Inside(PixelsOf(widget), width, height))
            .Select(widget => widget.GetProperty("id").GetString());

        Assert.Multiple(() =>
        {
            Assert.That(
                (root.Width, root.Height),
                Is.EqualTo((width, height)),
                "the pixels the screen was laid out over");
            Assert.That(outside, Is.Empty, "the widgets laid out past the window's own pixels");
        });
    }

    [TestCase(50)]
    [TestCase(100)]
    [TestCase(200)]
    [TestCase(300)]
    public void Click_AtAnInterfaceSize_ReachesEveryButtonOfTheScreen(int percent)
    {
        this.WriteTheInterfaceSize(percent);
        using var game = IdleGameRun.Open(AWindowOfItsOwn(percent), IdleGameRun.BesideTheProgram);
        game.Frame();

        var refusal = game.Screens.Click(LowInThePanel, game.Milliseconds);

        Assert.That(refusal, Is.EqualTo(InputRefusal.None), $"the click on {LowInThePanel}");
    }

    /// <summary>
    /// The size typed into the settings screen's own field, which is how a player changes it while the game
    /// runs: the frame after it commits lays the screen out over the whole window at the new size, which is
    /// read back from the tree the running game serves a client.
    /// </summary>
    [Test]
    public void TypeInto_TheSizeFieldWhileTheGameRuns_LaysTheScreenOutOverTheWholeWindow()
    {
        this.WriteTheInterfaceSize(100);
        using var game = IdleGameRun.Open(TheSettingsScreen(), IdleGameRun.BesideTheProgram);
        game.Frame();

        var typed = game.Screens.TypeInto(TheSizeField, "200");
        game.Frame();
        var (width, height) = AWindowThatHoldsThePanel(TwiceTheSize);
        var root = RootOfTheServedTree(game);

        Assert.Multiple(() =>
        {
            Assert.That(typed, Is.EqualTo(InputRefusal.None), $"the typing into {TheSizeField}");
            Assert.That(
                game.Choices.Engine.InterfaceScalePercent,
                Is.EqualTo(TwiceTheSize),
                "the size in force after the frame that took what was typed");
            Assert.That(
                (root.Width, root.Height),
                Is.EqualTo((width, height)),
                "the pixels the screen was laid out over once the new size was in force");
        });
    }

    // The tree as a control client reads it: asked for on a thread of its own and served at the point of a
    // frame, which is the only way to read the screen a running game has laid out.
    private static (int X, int Y, int Width, int Height) RootOfTheServedTree(IdleGameRun game)
    {
        using var written = new MemoryStream();
        var read = Task.Run(() => game.Screens.Reads.Read(
            written, from: 0, ScreenCopy.DefaultLimit, ScreenCopy.TheRowsOnShow, ScreenCopy.DefaultRowLimit));
        var waited = Stopwatch.StartNew();
        while (!read.IsCompleted)
        {
            Assert.That(waited.Elapsed, Is.LessThan(Patience), "the screen served no read");
            game.Frame();
        }

        _ = read.GetAwaiter().GetResult();
        using var tree = JsonDocument.Parse(written.ToArray());
        return PixelsOf(tree.RootElement.GetProperty("widgets").EnumerateArray().First());
    }

    private static JsonElement[] WidgetsOf(string reported)
    {
        using var json = JsonDocument.Parse(reported);
        return json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets")
            .EnumerateArray()
            .Select(widget => widget.Clone())
            .ToArray();
    }

    private static (int X, int Y, int Width, int Height) PixelsOf(JsonElement widget)
    {
        var box = widget.GetProperty("pixelBounds");
        return (
            box.GetProperty("x").GetInt32(),
            box.GetProperty("y").GetInt32(),
            box.GetProperty("width").GetInt32(),
            box.GetProperty("height").GetInt32());
    }

    private static bool Inside((int X, int Y, int Width, int Height) box, int width, int height) =>
        box.X >= 0
        && box.Y >= 0
        && box.X + box.Width <= width
        && box.Y + box.Height <= height;

    // The window that holds the whole panel at that size and no more. Every percentage the tests name divides
    // the panel exactly, so the window is a whole number of logical units and the layout loses no pixel to
    // rounding (UiScale.LogicalOf rounds down, so a window that is not a whole number of units keeps one
    // pixel the layout cannot reach).
    private static (int Width, int Height) AWindowThatHoldsThePanel(int percent) =>
        (PanelWidth * percent / 100, PanelHeight * percent / 100);

    // The settings file the run reads at start-up, so the size is the one a player already chose rather than
    // one this test changes afterwards.
    private void WriteTheInterfaceSize(int percent)
    {
        Directory.CreateDirectory(_saves.Player);
        var chosen = percent.ToString(CultureInfo.InvariantCulture);
        File.WriteAllText(
            Path.Combine(_saves.Player, "settings.json"),
            $$"""
            {
              "formatVersion": 1,
              "settings": {
                "economicon:interface-scale": {{chosen}}
              }
            }

            """);
    }

    // The settings screen in a window that holds the panel at twice the size, which is where the typing takes
    // it: a window that held it only at the size it starts from would cut the screen off for its own want.
    private IdleGameArguments TheSettingsScreen() =>
        AWindowOfItsOwn(TwiceTheSize) with { Screen = "idle.screens:settings" };

    private IdleGameArguments AWindowOfItsOwn(int percent) =>
        new(IdleGameArguments.FewestTicks,
            IdleGameArguments.DefaultSeed,
            Width: AWindowThatHoldsThePanel(percent).Width,
            Height: AWindowThatHoldsThePanel(percent).Height,
            Report: null,
            Saves: _saves.Folder,
            AutosaveSeconds: 0,
            PlayerFolder: _saves.Player);
}
