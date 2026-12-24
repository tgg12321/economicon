// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// A change the player makes to the engine's window settings reaching a real window: the mode it is put in,
/// the display it is moved to, and the frames that ask the system for nothing because nothing changed
/// (work/window-settings/plan.json, T4).
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
// The window is hidden: the owner games on this PC, and a build server has no display at all.
[NonParallelizable]
public sealed class EngineSettingsWindowTests
{
    private const string Title = "Economicon engine settings test";
    private const int Width = 320;
    private const int Height = 180;

    // A second screen beside whatever this system has, so the move from one display to another is reachable
    // on a build server too: every video driver the gate runs lists one display and no more, and what
    // MoveTo asks of the window is worked out from the display's bounds alone.
    private static readonly Display Elsewhere = new("A screen to the right", new WindowPlace(4000, 0, 1920, 1080));

    private const string Prefix = "economicon-engine-settings-window-tests-";

    private App _app = null!;
    private Window _window = null!;
    private PlayerSettings _settings = null!;
    private EngineSettings _engine = null!;
    private string _folder = null!;

    [SetUp]
    public void OpenAWindowOverTheEnginesSettings()
    {
        _app = new App(createGpuDevice: false);
        _window = new Window(_app, Title, Width, Height);
        _settings = new PlayerSettings();
        _engine = new EngineSettings(_settings, [.. _app.ListDisplays(), Elsewhere]);
        _folder = Path.Combine(
            Path.GetTempPath(), FormattableString.Invariant($"{Prefix}{Guid.NewGuid():N}"));
    }

    [TearDown]
    public void CloseTheWindow()
    {
        _window.Dispose();
        _app.Dispose();

        // A recursive delete cannot be undone, so it runs only on a path this fixture made: under the
        // machine's temporary folder, named with this fixture's own prefix (CLAUDE.md, on deleting files).
        var mine = Path.Combine(Path.GetTempPath(), Prefix);
        if (!_folder.StartsWith(mine, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Not deleting '{_folder}': it is not a folder this test made.");
        }

        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void ApplyAnyChange_AtTheNextStartOverTheSamePlayerFolder_PutsTheWindowBackAsTheLastRunLeftIt()
    {
        var where = PlayerFolder.At(_folder);
        using (var lastRun = new SettingsFile(where, _settings))
        {
            _settings.SetChoice(EngineSettings.WindowModeId, "maximized");
            _settings.SetChoice(EngineSettings.DisplayId, Elsewhere.Id);
            _settings.SetWhole(EngineSettings.InterfaceScaleId, 150);
            lastRun.SaveAnyChange();
            lastRun.WaitForTheSave();
        }

        var atTheNextStart = new PlayerSettings();
        var engine = new EngineSettings(atTheNextStart, [.. _app.ListDisplays(), Elsewhere]);
        using var file = new SettingsFile(where, atTheNextStart);
        var applied = engine.ApplyAnyChange(_window);

        Assert.Multiple(() =>
        {
            Assert.That(engine.Mode, Is.EqualTo(WindowMode.Maximized));
            Assert.That(engine.Display, Is.EqualTo(Elsewhere));
            Assert.That(engine.InterfaceScalePercent, Is.EqualTo(150));
            Assert.That(applied, Is.True, "the window this run opened is windowed on the first display");
            Assert.That(_window.Mode, Is.EqualTo(WindowMode.Maximized));
            Assert.That(file.SavesWritten, Is.Zero, "a start that changed nothing writes nothing");
        });
    }

    [Test]
    public void ApplyAnyChange_WithNothingSetSinceTheWindowOpened_AsksTheSystemForNothing()
    {
        Assert.That(_engine.ApplyAnyChange(_window), Is.False);
        Assert.That(_window.Mode, Is.EqualTo(WindowMode.Windowed));
    }

    [TestCase("borderless-fullscreen", WindowMode.BorderlessFullscreen)]
    [TestCase("maximized", WindowMode.Maximized)]
    public void ApplyAnyChange_AfterTheWindowModeIsSet_PutsTheWindowInThatMode(string option, WindowMode expected)
    {
        _settings.SetChoice(EngineSettings.WindowModeId, option);

        Assert.That(_engine.ApplyAnyChange(_window), Is.True);
        Assert.That(_window.Mode, Is.EqualTo(expected));
    }

    [Test]
    public void ApplyAnyChange_OnTheFrameAfterItPutTheWindowInAMode_AsksTheSystemForNothingAgain()
    {
        _settings.SetChoice(EngineSettings.WindowModeId, "borderless-fullscreen");
        _engine.ApplyAnyChange(_window);

        Assert.That(_engine.ApplyAnyChange(_window), Is.False);
        Assert.That(_window.Mode, Is.EqualTo(WindowMode.BorderlessFullscreen));
    }

    [Test]
    public void ApplyAnyChange_AfterTheWindowModeIsSetBackToWindowed_MakesItAnOrdinaryWindowAgain()
    {
        _settings.SetChoice(EngineSettings.WindowModeId, "borderless-fullscreen");
        _engine.ApplyAnyChange(_window);

        _settings.SetChoice(EngineSettings.WindowModeId, "windowed");

        Assert.That(_engine.ApplyAnyChange(_window), Is.True);
        Assert.That(_window.Mode, Is.EqualTo(WindowMode.Windowed));
        Assert.That(_window.Place.Width, Is.EqualTo(Width), "it comes back at the size it was an ordinary window at");
    }

    [Test]
    public void ApplyAnyChange_AfterTheDisplayIsSetToAnotherScreen_PutsTheWindowInTheMiddleOfIt()
    {
        _settings.SetChoice(EngineSettings.DisplayId, Elsewhere.Id);

        Assert.That(_engine.ApplyAnyChange(_window), Is.True);
        Assert.That(_engine.Display, Is.EqualTo(Elsewhere));
        Assert.That(_window.Place, Is.EqualTo(WindowPlace.InTheMiddleOf(Elsewhere, Width, Height)));
    }

    [Test]
    public void ApplyAnyChange_AfterTheDisplayIsSetToTheOneTheWindowIsAlreadyOn_AsksTheSystemForNothing()
    {
        _settings.SetChoice(EngineSettings.DisplayId, _app.ListDisplays()[0].Id);

        Assert.That(_engine.ApplyAnyChange(_window), Is.False);
    }

    [Test]
    public void ApplyAnyChange_OnFrameAfterFrameWithNothingSet_AllocatesNothing()
    {
        var asked = true;

        var allocated = Allocation.Measure(20, 1000, _ => asked = _engine.ApplyAnyChange(_window));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(asked, Is.False, "the measured frames really did look for a change");
        });
    }

    [Test]
    public void ApplyAnyChange_AfterTheInterfaceScaleAloneIsSet_AsksTheWindowForNothing()
    {
        _settings.SetWhole(EngineSettings.InterfaceScaleId, 150);

        Assert.That(_engine.ApplyAnyChange(_window), Is.False, "the interface's scale is the interface's, not the window's");
        Assert.That(_engine.InterfaceScalePercent, Is.EqualTo(150));
    }
}
