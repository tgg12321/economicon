// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Platform.Tests;

/// <summary>
/// The settings the engine declares for itself - which window mode, which display, how large the interface -
/// read over a display list of the test's own, so what a real machine cannot be made to show is reachable
/// without SDL (work/window-settings/plan.json, T4).
/// </summary>
internal sealed class EngineSettingsTests
{
    private static readonly Display First = new("First screen", new WindowPlace(0, 0, 2560, 1440));
    private static readonly Display Second = new("Second screen", new WindowPlace(2560, 0, 1920, 1080));

    private PlayerSettings _settings = null!;
    private EngineSettings _engine = null!;

    [SetUp]
    public void DeclareTheEnginesSettings()
    {
        _settings = new PlayerSettings();
        _engine = new EngineSettings(_settings, [First, Second]);
    }

    [Test]
    public void EngineSettings_OverAFreshRegistry_StandAtAnOrdinaryWindowOnTheFirstDisplayAtNoExtraScale()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_engine.Mode, Is.EqualTo(WindowMode.Windowed));
            Assert.That(_engine.Display, Is.EqualTo(First));
            Assert.That(_engine.InterfaceScalePercent, Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged));
        });
    }

    [TestCase("windowed", WindowMode.Windowed)]
    [TestCase("borderless-fullscreen", WindowMode.BorderlessFullscreen)]
    [TestCase("maximized", WindowMode.Maximized)]
    public void Mode_AfterTheWindowModeIsSetToOneOfItsOptions_IsThatMode(string option, WindowMode expected)
    {
        _settings.SetChoice(EngineSettings.WindowModeId, option);

        Assert.That(_engine.Mode, Is.EqualTo(expected));
    }

    [Test]
    public void Mode_WhenTheWindowModeIsSetToSomethingNoSystemOffers_IsRefusedNamingEveryMode()
    {
        var refused = Assert.Throws<ArgumentException>(
            () => _settings.SetChoice(EngineSettings.WindowModeId, "exclusive-fullscreen"));

        Assert.That(refused!.Message, Does.Contain("windowed").And.Contains("borderless-fullscreen").And.Contains("maximized"));
        Assert.That(_engine.Mode, Is.EqualTo(WindowMode.Windowed), "a refused set changes nothing");
    }

    [Test]
    public void Display_AfterItIsSetToAnotherDisplaysIdentity_IsThatDisplay()
    {
        _settings.SetChoice(EngineSettings.DisplayId, Second.Id);

        Assert.That(_engine.Display, Is.EqualTo(Second));
    }

    [Test]
    public void Display_WhenItIsSetToADisplayTheSystemNoLongerLists_IsRefusedAndStandsAtTheFirst()
    {
        var refused = Assert.Throws<ArgumentException>(
            () => _settings.SetChoice(EngineSettings.DisplayId, "A screen that went away at 0,0"));

        Assert.That(refused!.Message, Does.Contain(First.Id).And.Contains(Second.Id));
        Assert.That(_engine.Display, Is.EqualTo(First));
    }

    [TestCase(EngineSettings.SmallestInterfaceScale)]
    [TestCase(150)]
    [TestCase(EngineSettings.LargestInterfaceScale)]
    public void InterfaceScalePercent_AfterItIsSetWithinItsRange_IsWhatWasSet(int percent)
    {
        _settings.SetWhole(EngineSettings.InterfaceScaleId, percent);

        Assert.That(_engine.InterfaceScalePercent, Is.EqualTo(percent));
    }

    [TestCase(EngineSettings.SmallestInterfaceScale - 1)]
    [TestCase(EngineSettings.LargestInterfaceScale + 1)]
    public void InterfaceScalePercent_WhenItIsSetOutsideItsRange_IsRefusedNamingTheRange(int percent)
    {
        var refused = Assert.Throws<ArgumentException>(
            () => _settings.SetWhole(EngineSettings.InterfaceScaleId, percent));

        Assert.That(
            refused!.Message,
            Does.Contain(EngineSettings.SmallestInterfaceScale.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .And.Contains(EngineSettings.LargestInterfaceScale.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.That(_engine.InterfaceScalePercent, Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged));
    }

    [Test]
    public void Set_AnyOfTheEnginesOwnSettings_SaysTheChangeHasTakenEffectWithNoRestart()
    {
        var mode = _settings.SetChoice(EngineSettings.WindowModeId, "maximized");
        var display = _settings.SetChoice(EngineSettings.DisplayId, Second.Id);
        var scale = _settings.SetWhole(EngineSettings.InterfaceScaleId, 150);

        Assert.Multiple(() =>
        {
            Assert.That(mode, Is.EqualTo(SettingEffect.AtOnce));
            Assert.That(display, Is.EqualTo(SettingEffect.AtOnce));
            Assert.That(scale, Is.EqualTo(SettingEffect.AtOnce), "the next frame reads it");
        });
    }

    [Test]
    public void EngineSettings_OverARegistryThatAlreadyHasThem_IsRefusedBecauseOneIdIsOneSetting() =>
        Assert.Throws<ArgumentException>(() => new EngineSettings(_settings, [First]));

    [Test]
    public void EngineSettings_WithNoDisplayToOpenOn_IsRefusedSayingSo()
    {
        var refused = Assert.Throws<ArgumentException>(() => new EngineSettings(new PlayerSettings(), []));

        Assert.That(refused!.Message, Does.Contain("display"));
    }

    // What a tool with no screen declares: the two settings a window is not needed to hold. The display is
    // left undeclared on purpose, so a player's saved choice of screen is kept as it stands rather than
    // falling back to a stand-in this process made up (work/window-settings/progress.md, T7).
    [Test]
    public void WhereThereIsNoScreen_OverAFreshRegistry_DeclaresTheWindowModeAndTheInterfaceScaleAndNoDisplay()
    {
        var settings = new PlayerSettings();

        _ = EngineSettings.WhereThereIsNoScreen(settings);

        Assert.That(
            settings.List().Select(static setting => setting.Id.ToString()),
            Is.EqualTo(new[] { EngineSettings.InterfaceScaleId.ToString(), EngineSettings.WindowModeId.ToString() }));
    }

    [Test]
    public void WhereThereIsNoScreen_TheTwoItDeclares_AreTheSameAsTheOnesAWindowGets()
    {
        var screenless = new PlayerSettings();

        _ = EngineSettings.WhereThereIsNoScreen(screenless);

        var withAScreen = _settings.List().Where(static setting => setting.Id != EngineSettings.DisplayId);
        Assert.That(
            screenless.List().Select(Described),
            Is.EqualTo(withAScreen.Select(Described)));
    }

    [Test]
    public void WhereThereIsNoScreen_OverARegistryThatAlreadyHasThem_IsRefusedBecauseOneIdIsOneSetting() =>
        Assert.Throws<ArgumentException>(() => EngineSettings.WhereThereIsNoScreen(_settings));

    // A screenless run reads its own settings through the instance, exactly as a run with a window does:
    // that is what carries the player's interface scale onto the frames of a game drawing offscreen
    // (work/m7-idle-game/plan.json, T8).
    [Test]
    public void WhereThereIsNoScreen_TheSettingsItAnswers_AreTheModeAndTheScaleThePlayerChose()
    {
        var settings = new PlayerSettings();
        var engine = EngineSettings.WhereThereIsNoScreen(settings);

        settings.SetChoice(EngineSettings.WindowModeId, "maximized");
        settings.SetWhole(EngineSettings.InterfaceScaleId, 175);

        Assert.Multiple(() =>
        {
            Assert.That(engine.Mode, Is.EqualTo(WindowMode.Maximized));
            Assert.That(engine.InterfaceScalePercent, Is.EqualTo(175));
        });
    }

    [Test]
    public void Display_WhereThereIsNoScreen_SaysNothingDeclaredOne()
    {
        var engine = EngineSettings.WhereThereIsNoScreen(new PlayerSettings());

        var refused = Assert.Throws<InvalidOperationException>(() => _ = engine.Display);

        Assert.That(refused!.Message, Does.Contain("display"));
    }

    // Everything a declaration fixes, so the two paths are compared by what they declared and not by name.
    private static string Described(DeclaredSetting setting) => string.Join(
        '|',
        setting.Id,
        setting.Kind,
        setting.Effect,
        setting.Minimum,
        setting.Maximum,
        setting.Default,
        string.Join(',', setting.Options));
}
