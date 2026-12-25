// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Platform;
using Economicon.UI;
using IdleGame.Presentation;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The settings screen as the running program shows it: every widget comes from the base pack's own layout,
/// theme and text files, each setting is changed by the widget ID the layout gave it, and the screen says
/// whether the change is in force now or waits for the next start (work/m7-idle-game/plan.json, T8).
/// </summary>
/// <remarks>Each test opens a GPU device, so the fixture runs on its own. Both folders are its own.</remarks>
[TestFixture]
[NonParallelizable]
public class SettingsScreenFromThePackTests
{
    /// <summary>A window the pack's own panel fits in, so the frames really draw every widget.</summary>
    private const string PanelWindow = "480x700";

    /// <summary>Every widget the pack's settings layout declares a setting is changed by.</summary>
    private static readonly string[] TheSettingsWidgets =
    [
        "idle.screens:interface-scale",
        "idle.screens:interface-scale-field",
        "idle.screens:window-size",
        "idle.screens:next-window-size",
        "idle.screens:window-mode",
        "idle.screens:next-window-mode",
        "idle.screens:key",
        "idle.screens:next-action",
        "idle.screens:next-key",
        "idle.screens:put-the-key-back",
    ];

    /// <summary>The key every action is moved onto where a test needs two of them to share one.</summary>
    private const Key OneKeyForThemAll = Key.Z;

    /// <summary>The interface size a test types in, as a percentage of the display's own.</summary>
    private const int TheScaleTyped = 175;

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveWhatTheRunsWrote() => _saves.Dispose();

    // The player folder of the test running now. A test that changes a setting writes it to the folder, and
    // every test here opens with the settings the packs declare, so no two tests may share one.
    private string ThisTestsPlayerFolder =>
        Path.Combine(_saves.Player, TestContext.CurrentContext.Test.Name);

    /// <summary>
    /// The screen is read back as the widget tree its layout file declares, under the IDs that file gave its
    /// widgets, so an agent reads and drives it without a window (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Run_AskedForTheSettingsScreen_ShowsEveryWidgetThePacksLayoutDeclares()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            [
                "--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder,
                "--player-folder", this.ThisTestsPlayerFolder, "--screen", "idle.screens:settings",
            ],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var shown = json.RootElement.GetProperty("screen");
        var ids = shown.GetProperty("tree").GetProperty("widgets").EnumerateArray()
            .Select(widget => widget.GetProperty("id").GetString())
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(shown.GetProperty("screen").GetString(), Is.EqualTo("idle.screens:settings"));
            Assert.That(ids, Is.SupersetOf(TheSettingsWidgets));
            Assert.That(shown.GetProperty("glyphsDrawn").GetInt32(), Is.Positive, "it drew no text");
        });
    }

    [Test]
    public void Click_OfTheNextWindowSizeByItsId_ChoosesAnotherSizeAndSaysItWaitsForTheNextStart()
    {
        using var game = AGameOnTheSettingsScreen();
        var before = game.Choices.WindowSizeInForce;

        var refusal = game.Screens.Click("idle.screens:next-window-size", game.Frames);
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None), "the pointer could not reach the button");
            Assert.That(game.Choices.WindowSizeInForce, Is.Not.EqualTo(before));
            Assert.That(game.Readings.WhenTheChangeActs, Is.EqualTo("at-the-next-start"));
            Assert.That(
                game.Host.Size,
                Is.EqualTo((480, 700)),
                "the window this run opened at is not changed under it");
        });
    }

    [Test]
    public void Click_OfTheNextWindowModeByItsId_PutsTheWindowInAnotherModeAtOnce()
    {
        using var game = AGameOnTheSettingsScreen();
        var before = game.Choices.WindowModeInForce;

        var refusal = game.Screens.Click("idle.screens:next-window-mode", game.Frames);
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
            Assert.That(game.Choices.WindowModeInForce, Is.Not.EqualTo(before));
            Assert.That(game.Readings.WhenTheChangeActs, Is.EqualTo("at-once"));
        });
    }

    /// <summary>
    /// The interface size typed into the screen's own field is in force on the very next frame of the screen
    /// itself, which is the whole point of a change that takes effect at once.
    /// </summary>
    [Test]
    public void TypedIntoTheScaleField_ANewInterfaceSize_IsInForceOnTheNextFrame()
    {
        using var game = AGameOnTheSettingsScreen();
        var widgets = game.Screens.Widgets;

        game.Screens.TypeInto("idle.screens:interface-scale-field", "175");
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(game.Choices.Engine.InterfaceScalePercent, Is.EqualTo(175));
            Assert.That(game.Readings.InterfaceScaleInForce, Is.EqualTo("175"));
            Assert.That(game.Readings.WhenTheChangeActs, Is.EqualTo("at-once"));
            Assert.That(game.Screens.Widgets, Is.EqualTo(widgets), "the screen was rebuilt rather than relaid");
        });
    }

    /// <summary>
    /// A number outside the range the engine declares the setting with is refused by the field itself, so
    /// the scale in force does not move and the registry is never asked.
    /// </summary>
    [Test]
    public void TypedIntoTheScaleField_ANumberTheSettingDoesNotHold_LeavesTheScaleAsItStands()
    {
        using var game = AGameOnTheSettingsScreen();

        game.Screens.TypeInto("idle.screens:interface-scale-field", "900");
        game.Frame();

        Assert.That(
            game.Choices.Engine.InterfaceScalePercent,
            Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged));
    }

    /// <summary>
    /// The same three choices made from the open window rather than by widget ID: the real mouse on the
    /// button that steps to the next window size, and then to the next window mode. The bug this catches is
    /// a settings screen a player at the window cannot reach.
    /// </summary>
    [Test]
    public void Click_AtThePixelsOfTheNextSizeAndMode_ChoosesAnotherOfEach()
    {
        using var game = AGameOnTheSettingsScreen();
        var size = game.Choices.WindowSizeInForce;
        var mode = game.Choices.WindowModeInForce;

        var afterTheSize = AtTheWindow.PressByPointer(game, "idle.screens:next-window-size");
        var afterTheMode = AtTheWindow.PressByPointer(game, "idle.screens:next-window-mode");

        Assert.Multiple(() =>
        {
            Assert.That(afterTheSize, Is.EqualTo(GameScreens.Settings.ToString()), "the screen was left");
            Assert.That(afterTheMode, Is.EqualTo(GameScreens.Settings.ToString()), "the screen was left");
            Assert.That(game.Choices.WindowSizeInForce, Is.Not.EqualTo(size));
            Assert.That(game.Choices.WindowModeInForce, Is.Not.EqualTo(mode));
        });
    }

    /// <summary>
    /// A new interface size typed at the real keyboard, reached by the key that moves the focus: the setting
    /// is in force and the screen's own layout follows it, which is what the player asked for. A screen laid
    /// out at the old size would leave the player with a setting that did nothing.
    /// </summary>
    [Test]
    public void Typed_ANewInterfaceSizeAtTheKeyboard_IsInForceAndTheScreenIsLaidOutLarger()
    {
        using var game = AGameOnTheSettingsScreen();
        var before = TheWidthOfThePanel(game);
        Assert.That(
            AtTheWindow.FocusByTheKeyboard(game, "idle.screens:interface-scale-field"),
            Is.EqualTo("idle.screens:interface-scale-field"));

        game.Host.Injection.TypeText("175");
        game.Frame();
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(game.Choices.Engine.InterfaceScalePercent, Is.EqualTo(TheScaleTyped));
            Assert.That(
                TheWidthOfThePanel(game),
                Is.EqualTo((before * TheScaleTyped) / 100).Within(2),
                "the screen was not laid out at the size the player asked for");
        });
    }

    /// <summary>
    /// How wide the pack's own panel is drawn, in pixels: what a change to the interface size moves, because
    /// the screen is laid out in whole logical units and drawn at the player's own scale.
    /// </summary>
    private static int TheWidthOfThePanel(IdleGameRun game)
    {
        using var json = JsonDocument.Parse(game.Report().ToJson());
        var widgets = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets");
        return widgets[AtTheWindow.TheWidgetCalled(widgets, "idle.screens:settings-panel")]
            .GetProperty("pixelBounds").GetProperty("width").GetInt32();
    }

    /// <summary>
    /// The key one of the game's own actions answers to, moved and put back by widget ID. Which actions
    /// there are is the packs' to say, so the screen shows one the load bound a key to.
    /// </summary>
    [Test]
    public void Click_OfTheNextKeyByItsId_MovesTheActionOnViewOntoAnotherKeyAndBack()
    {
        using var game = AGameOnTheSettingsScreen();
        var action = game.Readings.ActionInForce;
        var first = game.Readings.KeyInForce;

        game.Screens.Click("idle.screens:next-key", game.Frames);
        game.Frame();
        var moved = game.Readings.KeyInForce;
        game.Screens.Click("idle.screens:put-the-key-back", game.Frames);
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(action, Is.Not.Empty, "the packs bound no action to a key at all");
            Assert.That(first, Is.Not.Empty);
            Assert.That(moved, Is.Not.EqualTo(first), "the action did not move onto another key");
            Assert.That(game.Readings.KeyInForce, Is.EqualTo(first), "the pack's own key did not come back");
            Assert.That(game.Readings.ActionInForce, Is.EqualTo(action), "the action on view changed under it");
        });
    }

    [Test]
    public void Click_OfTheNextActionByItsId_ShowsTheKeyOfAnotherActionThePacksBound()
    {
        using var game = AGameOnTheSettingsScreen();
        var first = game.Readings.ActionInForce;

        game.Screens.Click("idle.screens:next-action", game.Frames);
        game.Frame();

        Assert.That(game.Readings.ActionInForce, Is.Not.EqualTo(first));
    }

    /// <summary>
    /// Two actions may answer to one key - a mod binding an action of its own to a key this game's pack
    /// already uses leaves two - and the screen must still say which of them it is showing.
    /// </summary>
    [Test]
    public void Click_OfTheNextActionWhenEveryActionAnswersToOneKey_StillSaysWhichActionItShows()
    {
        using var game = AGameOnTheSettingsScreen();
        PutEveryActionOnOneKey(game);
        game.Frame();
        var first = game.Readings.ActionInForce;

        game.Screens.Click("idle.screens:next-action", game.Frames);
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.Empty, "the packs bound no action to a key at all");
            Assert.That(game.Readings.KeyInForce, Is.EqualTo(OneKeyForThemAll.ToString()));
            Assert.That(game.Readings.ActionInForce, Is.Not.EqualTo(first), "the action on view did not move");
        });
    }

    /// <summary>
    /// A warmed frame of the settings screen allocates nothing on the thread that draws: it is drawn every
    /// frame a player leaves it open, and a garbage collection is a hitch
    /// (.claude/rules/performance.md).
    /// </summary>
    [Test]
    public void Frame_ShowingTheSettingsScreen_AllocatesNoBytesOnTheFrameThread()
    {
        using var game = AGameOnTheSettingsScreen();

        var bytes = Economicon.Testing.Allocation.Measure(
            warmUpRuns: 32, measuredRuns: 32, _ => game.Frame());

        var shown = game.Report().Screen;
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(shown.Screen, Is.EqualTo(GameScreens.Settings.ToString()));
            Assert.That(shown.GlyphsDrawn, Is.Positive, "the measured frames drew no text");
        });
    }

    // Every action the load bound a key to, moved onto one key.
    private static void PutEveryActionOnOneKey(IdleGameRun game)
    {
        var bindings = game.Host.Bindings;
        for (var action = 0; action < bindings.ActionCount; action++)
        {
            bindings.Rebind(bindings.ActionAt(action), OneKeyForThemAll);
        }
    }

    // A game warmed on the settings screen, out of the packs beside the program, with the save slots and the
    // player folder of this test's own and the game's own timer off.
    private IdleGameRun AGameOnTheSettingsScreen()
    {
        var game = IdleGameRun.Open(
            new IdleGameArguments(
                Ticks: 1,
                IdleGameArguments.DefaultSeed,
                Width: 480,
                Height: 700,
                Report: null,
                Saves: _saves.Folder,
                AutosaveSeconds: 0,
                Screen: "idle.screens:settings",
                PlayerFolder: this.ThisTestsPlayerFolder),
            IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);
        return game;
    }
}
