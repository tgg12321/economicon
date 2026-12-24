// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleScene.Presentation;

namespace Economicon.Host.Tests;

/// <summary>
/// The example settings screen, from the layout file a pack commits to the widget a click lands on: every
/// kind of setting the engine declares has a widget of its own, driving one by its ID changes the setting it
/// stands for, and what a frame put into force is what the next frame of the screen and every view of the
/// host is drawn at (work/window-settings/plan.json, T8).
/// </summary>
public sealed class SettingsScreenTests
{
    private const int PixelSize = 8;
    private const int Width = 640;
    private const int Height = 360;

    /// <summary>The widget each button of the window mode setting is named by, in the layout file's order.</summary>
    private const string Windowed = "sample.settings:windowed";

    private const string BorderlessFullscreen = "sample.settings:borderless-fullscreen";

    private const string Maximized = "sample.settings:maximized";

    private const string NextDisplay = "sample.settings:next-display";

    /// <summary>The text widget each setting's value in force is shown by.</summary>
    private const string WindowModeShown = "sample.settings:window-mode";

    private const string DisplayShown = "sample.settings:display";

    private const string ScaleShown = "sample.settings:interface-scale";

    /// <summary>
    /// What a player's mod of data alone changes about the example screen: the wording of one button, and
    /// the holder of the field a scale is typed into, each named by the widget's own ID.
    /// </summary>
    private const string TheModsChanges = """
        [
          { "type": "engine:widget", "id": "sample.settings:windowed",
            "patch": { "text": "In a window of its own" } },
          { "type": "engine:widget", "id": "sample.settings:interface-scale-field",
            "patch": { "holder": "sample.settings:window-mode-options" } }
        ]
        """;

    // Two screens, so the display setting has a second option to move to and round from. The system's own
    // displays are never read here: what a window would open on is a list the caller hands over.
    private static readonly Display OneScreen = new("A screen", new WindowPlace(0, 0, 1920, 1080));

    private static readonly Display ASecondScreen =
        new("A screen to the right", new WindowPlace(1920, 0, 2560, 1440));

    [Test]
    public void Open_TheLayoutFileOfTheExampleScreen_BuildsAWidgetForEachSettingTheEngineDeclares()
    {
        var screen = TheScreen(out _, out _);

        var copy = new ScreenCopy();
        copy.Take(screen.Tree, frame: 1);

        Assert.That(
            IdsAndKindsOf(copy),
            Is.EqualTo(new[]
            {
                // The screen's own root, which no file names, and then the widgets a parent holds as one run
                // of the tree: the body's six, and the three buttons of the row among them.
                "/ engine:column",
                "sample.settings:body engine:column",
                $"{WindowModeShown} engine:text",
                "sample.settings:window-mode-options engine:row",
                $"{DisplayShown} engine:text",
                $"{NextDisplay} engine:button",
                $"{ScaleShown} engine:text",
                $"{SettingsScreen.ScaleField} engine:number-field",
                $"{Windowed} engine:button",
                $"{BorderlessFullscreen} engine:button",
                $"{Maximized} engine:button",
            }));
    }

    [TestCase(Windowed, WindowMode.Windowed, "windowed")]
    [TestCase(BorderlessFullscreen, WindowMode.BorderlessFullscreen, "borderless-fullscreen")]
    [TestCase(Maximized, WindowMode.Maximized, "maximized")]
    public void Click_TheButtonOfOneWindowMode_PutsThatModeInForceAndShowsIt(
        string button, WindowMode mode, string option)
    {
        var screen = TheScreen(out _, out var engine);

        var refusal = screen.Click(button, atMilliseconds: 1);
        screen.NextFrame(Width, Height, displayScale: 1f);

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
            Assert.That(engine.Mode, Is.EqualTo(mode), "the setting the button stands for is in force");
            Assert.That(
                screen.Tree.TextOf(screen.Tree.WidgetOf(WindowModeShown)).ToString(),
                Is.EqualTo(option),
                "and the screen shows what the setting holds, in the setting's own words");
        });
    }

    [Test]
    public void Click_TheNextDisplayButtonTwice_MovesToTheOtherScreenAndRoundToTheFirst()
    {
        var screen = TheScreen(out _, out var engine);

        screen.Click(NextDisplay, atMilliseconds: 1);
        screen.NextFrame(Width, Height, displayScale: 1f);
        var second = engine.Display;
        var shown = screen.Tree.TextOf(screen.Tree.WidgetOf(DisplayShown)).ToString();
        screen.Click(NextDisplay, atMilliseconds: 2);
        screen.NextFrame(Width, Height, displayScale: 1f);

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.EqualTo(ASecondScreen));
            Assert.That(shown, Is.EqualTo(ASecondScreen.Id), "which the screen shows as the setting holds it");
            Assert.That(engine.Display, Is.EqualTo(OneScreen), "and round to the first from the last");
        });
    }

    [Test]
    public void TypeInto_TheScaleFieldById_PutsThatScaleInForceAndLaysTheScreenOutAtIt()
    {
        var screen = TheScreen(out _, out var engine);
        var shownAt = screen.Tree.PixelRectangleOf(screen.Tree.WidgetOf(WindowModeShown)).Height;

        var refusal = screen.Tree.TypeInto(SettingsScreen.ScaleField, "150");
        screen.NextFrame(Width, Height, displayScale: 1f);

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
            Assert.That(engine.InterfaceScalePercent, Is.EqualTo(150));
            Assert.That(
                screen.Tree.TextOf(screen.Tree.WidgetOf(ScaleShown)).ToString(),
                Is.EqualTo("150"),
                "the screen shows the scale the player typed");
            Assert.That(
                screen.Tree.PixelRectangleOf(screen.Tree.WidgetOf(WindowModeShown)).Height,
                Is.EqualTo(shownAt * 3 / 2),
                "and the screen itself is laid out at the scale it just put into force");
        });
    }

    // The layout file writes the range of the field, and a mod may write a wider one than the engine declared
    // the setting with. The registry refuses a value outside its own range by throwing, and a frame is no
    // place to be refused: what the field holds is offered only where the setting could hold it.
    [Test]
    public void NextFrame_WithAScaleTypedThatTheSettingDoesNotHold_LeavesTheScaleAsItWas()
    {
        var screen = TheScreen(out var settings, out var engine);
        settings.SetWhole(EngineSettings.InterfaceScaleId, 150);

        screen.Tree.TypeInto(SettingsScreen.ScaleField, "400");
        screen.NextFrame(Width, Height, displayScale: 1f);

        Assert.That(engine.InterfaceScalePercent, Is.EqualTo(150));
    }

    // The field goes on holding the number the player typed, and a change made anywhere else while the screen
    // is open is the newer one: the screen takes what was typed once and never puts it back.
    [Test]
    public void NextFrame_AfterTheScaleWasSetElsewhereThanTheScreen_LeavesTheNewerScaleInForce()
    {
        var screen = TheScreen(out var settings, out var engine);
        screen.Tree.TypeInto(SettingsScreen.ScaleField, "150");
        screen.NextFrame(Width, Height, displayScale: 1f);

        settings.SetWhole(EngineSettings.InterfaceScaleId, 125);
        screen.NextFrame(Width, Height, displayScale: 1f);

        Assert.Multiple(() =>
        {
            Assert.That(engine.InterfaceScalePercent, Is.EqualTo(125));
            Assert.That(
                screen.Tree.TextOf(screen.Tree.WidgetOf(ScaleShown)).ToString(),
                Is.EqualTo("125"),
                "and the screen shows the scale that is in force now");
        });
    }

    [Test]
    public void Take_TheScreenAfterASettingChanged_AnswersTheSameWidgetIdsInTheSameOrder()
    {
        var screen = TheScreen(out _, out _);
        var before = new ScreenCopy();
        before.Take(screen.Tree, frame: 1);
        var ids = IdsAndKindsOf(before);

        screen.Click(BorderlessFullscreen, atMilliseconds: 1);
        screen.Tree.TypeInto(SettingsScreen.ScaleField, "200");
        screen.NextFrame(Width, Height, displayScale: 1f);
        var after = new ScreenCopy();
        after.Take(screen.Tree, frame: 2);

        Assert.That(IdsAndKindsOf(after), Is.EqualTo(ids));
    }

    /// <summary>
    /// What an agent with no window reads the screen as: one JSON object per widget, under the IDs the layout
    /// file gave them, which is the answer <c>ui:tree</c> carries (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void WriteTo_TheScreenAnAgentReads_NamesEveryWidgetByTheIdItsLayoutGaveIt()
    {
        var screen = TheScreen(out _, out _);
        var copy = new ScreenCopy();
        copy.Take(screen.Tree, frame: 1);

        var json = JsonOf(copy);

        TestContext.Out.WriteLine(json);
        Assert.That(
            JsonDocument.Parse(json).RootElement.GetProperty("widgets").EnumerateArray()
                .Select(widget => widget.GetProperty("id").GetString()),
            Does.Contain(SettingsScreen.ScaleField));
    }

    // Every frame of a screen a player is looking at and not touching: the three settings are read, the text
    // of each is compared with what the widget holds, and nothing is written or formatted.
    [Test]
    public void NextFrame_OfTheScreenWithNoSettingChanged_AllocatesNothing()
    {
        var screen = TheScreen(out _, out _);
        for (var warmUp = 0; warmUp < 10; warmUp++)
        {
            screen.NextFrame(Width, Height, displayScale: 1f);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 100; frame++)
        {
            screen.NextFrame(Width, Height, displayScale: 1f);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    /// <summary>
    /// The scale a player typed on the screen reaching every view of the host: the screen sets the registry,
    /// and the frame after it is drawn at the scale the player asked for, as any other change to the setting
    /// is (work/window-settings/goal.md, <i>Settings are declared</i>).
    /// </summary>
    [Test]
    public void NextFrame_AfterAScaleWasTypedOnTheScreen_DrawsEveryViewOfTheHostAtIt()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Warning);
        using var host = new GameHost(
            log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), Width, Height);
        var screen = TheScreen(out var settings, out var engine);
        host.UsePlayerSettings(engine);
        var seen = 0;
        host.OpenView(new NamespacedId("test:settings-screen"), frame => seen = frame.InterfaceScalePercent);
        host.NextFrame(default);
        var before = seen;

        screen.Tree.TypeInto(SettingsScreen.ScaleField, "150");
        screen.NextFrame(Width, Height, displayScale: 1f);
        host.NextFrame(default);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged));
            Assert.That(seen, Is.EqualTo(150), "the host's own view is drawn at what the screen put into force");
            Assert.That(settings.List(), Has.Exactly(3).Items, "the three settings the engine declares");
        });
    }

    /// <summary>
    /// A player's own mod over the example screen: the screen is the game's content, so every widget of it is
    /// reachable by ID from a pack of data alone (.claude/rules/moddability.md). The mod rewords one button
    /// and moves the field the scale is typed into up beside the window mode's buttons.
    /// </summary>
    [Test]
    public void Open_WithAPlayersModOverTheExampleScreen_BuildsTheScreenTheModAsksFor()
    {
        using var folder = TestFolder.Create();
        var mod = TestPacks.PackAt(
            folder,
            "sample.settings-mod",
            "sample.settings",
            ("defs/screens.json", TheModsChanges));

        var screen = TheScreen(out _, out _, mod);

        Assert.Multiple(() =>
        {
            Assert.That(
                screen.Tree.StateOf<ButtonWidget>(screen.Tree.WidgetOf(Windowed)).Label.Text,
                Is.EqualTo("In a window of its own"));
            Assert.That(
                screen.Tree.ParentOf(screen.Tree.WidgetOf(SettingsScreen.ScaleField)),
                Is.EqualTo(screen.Tree.WidgetOf("sample.settings:window-mode-options")),
                "the widget the mod moved is under the holder it named");
            Assert.That(
                screen.Click(Windowed, atMilliseconds: 1),
                Is.EqualTo(InputRefusal.None),
                "and the button the mod reworded still gives the command the layout bound to it");
        });
    }

    /// <summary>
    /// Opens the committed example pack the way a game does - a folder pack through
    /// <see cref="PackSet.Open"/>, the engine's presentation def types through a module, the screen library's
    /// own stage on the load - and builds the screen over a registry of this test's own.
    /// </summary>
    private static SettingsScreen TheScreen(
        out PlayerSettings settings, out EngineSettings engine, params string[] mods)
    {
        settings = new PlayerSettings();
        engine = new EngineSettings(settings, [OneScreen, ASecondScreen]);
        var views = new ViewModelTypes();
        views.Register(
            new NamespacedId("sample.settings:screens"),
            ViewModelType.Of<SettingsScreenView>(SettingsScreen.View));
        var screens = new ScreenLibrary(new WidgetTypes(), views);
        using var packs = PackSet.Open([ThePack, .. mods]);
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(new ScreenModule()), new RuleValueCatalogue([]), screens.Load);
        Assert.That(
            load.Errors,
            Is.Empty,
            string.Join("; ", load.Errors.Select(fault => $"{fault.Where}: {fault.Message}")));
        var opened = new SettingsScreen(screens, settings, engine, new FixedAdvanceFontFace(), PixelSize);
        opened.NextFrame(Width, Height, displayScale: 1f);
        return opened;
    }

    private static string ThePack =>
        Path.Combine(AppContext.BaseDirectory, "samples", "SettingsScreenPack");

    private static string[] IdsAndKindsOf(ScreenCopy copy) =>
        [.. Enumerable.Range(0, copy.Count).Select(at => $"{copy.IdOf(at)} {copy.KindOf(at)}")];

    private static string JsonOf(ScreenCopy copy)
    {
        var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes))
        {
            ScreenCopyJson.WriteTo(json, copy);
        }

        return Encoding.UTF8.GetString(bytes.ToArray());
    }
}
