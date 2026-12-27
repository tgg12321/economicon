// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Mercator.Platform;
using Mercator.Quality.Tests;
using Mercator.UI;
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

    /// <summary>The line that says when the change a player just made acts.</summary>
    private const string TheChangeActsLine = "idle.screens:when-the-change-acts";

    /// <summary>The action the mod with a key of its own binds, and the one it words nothing of.</summary>
    private const string TheModsAction = "idlegame.own-key:dig";

    private const string TheUnwordedAction = "idlegame.own-key:haul";

    /// <summary>
    /// The committed pack of a mod that binds two keys to actions of its own and words one of them.
    /// </summary>
    private static string TheModWithKeysOfItsOwn =>
        Path.Combine(Worktree.Root, "tests", "IdleGame.Rendering.Tests", "packs", "own-key");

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
            Assert.That(
                TheTextOf(game, TheChangeActsLine),
                Is.EqualTo("That change takes effect when the game next starts"));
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
            Assert.That(TheTextOf(game, TheChangeActsLine), Is.EqualTo("That change takes effect straight away"));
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
            Assert.That(game.Readings.InterfaceScaleInForce, Is.EqualTo(TheScaleTyped));
            Assert.That(TheTextOf(game, TheChangeActsLine), Is.EqualTo("That change takes effect straight away"));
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

        var bytes = Mercator.Testing.Allocation.Measure(
            warmUpRuns: 32, measuredRuns: 32, _ => game.Frame());

        var shown = game.Report().Screen;
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(shown.Screen, Is.EqualTo(GameScreens.Settings.ToString()));
            Assert.That(shown.GlyphsDrawn, Is.Positive, "the measured frames drew no text");
        });
    }

    /// <summary>
    /// The line about the keys reads the wording the packs give the action, not the ID the engine's own pack
    /// knows it by: before this task it said "mercator.ui:activate answers to Return", which is the
    /// engine's own name for a thing and nothing a player can read
    /// (work/idle-game-polish/goal.md, <i>The settings read plainly</i>). Every action a player can step to is
    /// read, and not the first alone: the game's own five went unworded behind the engine's until the engine's new
    /// name put them first (2026-12-27).
    /// </summary>
    [Test]
    public void Run_OnTheSettingsScreen_ReadsEveryActionsWordingAndNotItsId()
    {
        using var game = AGameOnTheSettingsScreen();
        var read = new HashSet<string>(StringComparer.Ordinal);

        while (read.Add(game.Readings.ActionInForce))
        {
            var said = TheTextOf(game, "idle.screens:key");
            Assert.Multiple(() =>
            {
                Assert.That(game.Readings.ActionInForce, Is.Not.Empty, "the packs bound no action to a key");
                Assert.That(said, Does.Not.Contain(":"), "the screen reads an ID of a pack's");
                Assert.That(said, Does.Contain(game.Readings.KeyInForce));
            });
            game.Screens.Click("idle.screens:next-action", game.Frames);
            game.Frame();
        }

        Assert.That(read, Is.SupersetOf(["idle:sell", "mercator.ui:activate"]), "the game's actions and the engine's");
    }

    /// <summary>
    /// The field for the interface size opens holding the size in force, so a player reads what he has
    /// before he types: an empty field is no number, which the field itself refuses, so the screen opened
    /// drawn as a fault nobody had made. It opens with the whole of that size selected, which is what makes
    /// the ink of its selected text the ink a player reads the screen's size in.
    /// </summary>
    [Test]
    public void Run_OnAFreshlyOpenedSettingsScreen_StartsTheScaleFieldAtTheSizeInForceAndRefusesNothing()
    {
        using var game = AGameOnTheSettingsScreen();

        using var json = JsonDocument.Parse(game.Report().ToJson());
        var widgets = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets");
        var field = widgets[AtTheWindow.TheWidgetCalled(widgets, "idle.screens:interface-scale-field")];

        Assert.Multiple(() =>
        {
            Assert.That(
                field.GetProperty("text").GetString(),
                Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged.ToString(CultureInfo.InvariantCulture)));
            Assert.That(field.GetProperty("state").GetProperty("refused").GetBoolean(), Is.False);
            Assert.That(
                field.GetProperty("state").GetProperty("selectionFrom").GetInt32(),
                Is.Zero,
                "the whole size is selected as the screen opens");
            Assert.That(
                field.GetProperty("state").GetProperty("selectionTo").GetInt32(),
                Is.EqualTo(
                    EngineSettings.InterfaceScaleWhenUnchanged.ToString(CultureInfo.InvariantCulture).Length));
        });
    }

    /// <summary>
    /// The line about when a change acts is off a screen nobody has changed anything on, and reads the words
    /// the pack gives the engine's own effect rather than the name the engine knows it by: it said "That
    /// change takes effect at-once" before this task (work/idle-game-polish/goal.md, <i>The settings read
    /// plainly</i>).
    /// </summary>
    [Test]
    public void Run_OnAFreshlyOpenedSettingsScreen_LeavesOutTheLineAboutWhenAChangeActs()
    {
        using var game = AGameOnTheSettingsScreen();

        using var json = JsonDocument.Parse(game.Report().ToJson());
        var widgets = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets");
        var line = widgets[AtTheWindow.TheWidgetCalled(widgets, TheChangeActsLine)];

        Assert.Multiple(() =>
        {
            Assert.That(line.GetProperty("shown").GetBoolean(), Is.False);
            Assert.That(game.Readings.WhenTheChangeActs, Is.Empty, "it says a change nobody made");
        });
    }

    /// <summary>
    /// A mod that binds a key to an action of its own and words that action in its own file is read on the
    /// settings screen in the mod's own words. Nothing in the game's code or packs names the mod or its
    /// action: the wording is looked up by the action's own ID (.claude/rules/moddability.md).
    /// </summary>
    [Test]
    public void Run_WithAModThatBindsAKeyToAnActionOfItsOwn_ReadsThatActionInTheModsOwnWords()
    {
        using var game = AGameOnTheSettingsScreen(TheModWithKeysOfItsOwn);
        ShowTheActionCalled(game, TheModsAction);

        var said = TheTextOf(game, "idle.screens:key");

        Assert.Multiple(() =>
        {
            Assert.That(game.Readings.ActionInForce, Is.EqualTo(TheModsAction));
            Assert.That(said, Is.EqualTo("Dig a hole answers to D"));
        });
    }

    /// <summary>
    /// An action no pack words is read as the ID itself, which a player can at least look up, rather than as
    /// a gap in the line: a mod wording nothing of its own must not leave the screen saying nothing.
    /// </summary>
    [Test]
    public void Run_WithAModWhoseActionNoPackWords_ReadsThatActionAsItsIdRatherThanAsNothing()
    {
        using var game = AGameOnTheSettingsScreen(TheModWithKeysOfItsOwn);
        ShowTheActionCalled(game, TheUnwordedAction);

        var said = TheTextOf(game, "idle.screens:key");

        Assert.That(said, Is.EqualTo($"{TheUnwordedAction} answers to E"));
    }

    // Clicks to the next action until the screen is showing the one named, as a player stepping through them
    // would. Every action the load bound a key to is reached, so a run that has not bound this one fails
    // here rather than in the assertion.
    private static void ShowTheActionCalled(IdleGameRun game, string action)
    {
        for (var step = 0; step <= game.Host.Bindings.ActionCount; step++)
        {
            if (string.Equals(game.Readings.ActionInForce, action, StringComparison.Ordinal))
            {
                return;
            }

            game.Screens.Click("idle.screens:next-action", game.Frames);
            game.Frame();
        }

        Assert.Fail($"the load bound no key to '{action}', so the screen never showed it");
    }

    // What one widget of the screen says, as an agent reads it out of the tree.
    private static string TheTextOf(IdleGameRun game, string id)
    {
        using var json = JsonDocument.Parse(game.Report().ToJson());
        var widgets = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets");
        return widgets[AtTheWindow.TheWidgetCalled(widgets, id)].GetProperty("text").GetString() ?? "";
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
    private IdleGameRun AGameOnTheSettingsScreen(params string[] mods)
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
                PlayerFolder: this.ThisTestsPlayerFolder,
                Mods: [.. mods]),
            IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);
        return game;
    }
}
