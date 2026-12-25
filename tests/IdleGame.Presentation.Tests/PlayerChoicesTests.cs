// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using NUnit.Framework;

namespace IdleGame.Presentation.Tests;

/// <summary>
/// The settings the idle game declares for its player: the engine's own window mode and interface scale,
/// the size the window opens at, and which of the game's actions a player may move onto a key of their own
/// (work/m7-idle-game/plan.json, T8).
/// </summary>
internal sealed class PlayerChoicesTests
{
    private PlayerSettings _registry = null!;
    private PlayerChoices _choices = null!;

    [SetUp]
    public void DeclareTheGamesChoices()
    {
        _registry = new PlayerSettings();
        _choices = new PlayerChoices(_registry);
    }

    [Test]
    public void PlayerChoices_OverAFreshRegistry_DeclareTheWindowSizeTheModeAndTheScaleAndNoDisplay() =>
        Assert.That(
            _registry.List().Select(static setting => setting.Id.ToString()),
            Is.EquivalentTo(new[]
            {
                EngineSettings.InterfaceScaleId.ToString(),
                EngineSettings.WindowModeId.ToString(),
                PlayerChoices.WindowSizeId.ToString(),
            }),
            "the display is left undeclared: this game draws into no window of a player's choosing");

    [Test]
    public void WindowSize_OfAFreshRegistry_IsTheSizeTheBudgetIsStatedAt() =>
        Assert.That(_choices.WindowSize, Is.EqualTo((2560, 1440)));

    [Test]
    public void ChooseTheNextWindowSize_FromTheLastOption_ComesRoundToTheFirstAndWaitsForTheNextStart()
    {
        var sizes = PlayerChoices.WindowSizes.Length;
        var effects = new SettingEffect[sizes];
        for (var at = 0; at < sizes; at++)
        {
            effects[at] = _choices.ChooseTheNextWindowSize();
        }

        Assert.Multiple(() =>
        {
            Assert.That(effects, Is.All.EqualTo(SettingEffect.AtTheNextStart));
            Assert.That(_choices.WindowSize, Is.EqualTo((2560, 1440)), "round to where it started");
        });
    }

    [Test]
    public void ChooseTheNextWindowSize_FromTheDefault_ComesRoundToTheSmallestSizeTheGameOffers()
    {
        _ = _choices.ChooseTheNextWindowSize();

        Assert.That(_choices.WindowSizeInForce, Is.EqualTo(PlayerChoices.WindowSizes[0]));
    }

    [Test]
    public void ChooseTheNextWindowMode_Once_MovesToTheNextModeTheEngineDeclaresAndTakesEffectAtOnce()
    {
        var effect = _choices.ChooseTheNextWindowMode();

        Assert.Multiple(() =>
        {
            Assert.That(effect, Is.EqualTo(SettingEffect.AtOnce));
            Assert.That(_choices.Engine.Mode, Is.EqualTo(WindowMode.BorderlessFullscreen));
        });
    }

    [Test]
    public void ScaleTheInterface_ToAPercentageTheSettingHolds_PutsItInForceAtOnce()
    {
        var effect = _choices.ScaleTheInterface(175);

        Assert.Multiple(() =>
        {
            Assert.That(effect, Is.EqualTo(SettingEffect.AtOnce));
            Assert.That(_choices.Engine.InterfaceScalePercent, Is.EqualTo(175));
        });
    }

    // A layout file writes the range of the field a scale is typed into, and a mod may write a wider one than
    // the engine declared the setting with: a frame is no place to be refused by the registry.
    [TestCase(49)]
    [TestCase(301)]
    public void ScaleTheInterface_ToAPercentageOutsideWhatTheEngineDeclared_LeavesTheScaleAsItStands(long percent)
    {
        Assert.That(_choices.ScaleTheInterface(percent), Is.Null);
        Assert.That(
            _choices.Engine.InterfaceScalePercent, Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged));
    }

    // The window size a run opens at is the player's, and a line that named one wins over it: the setting
    // only says what to open at when nothing was asked for.
    [Test]
    public void WindowSize_AfterASecondRegistryReadsWhatTheFirstChose_IsTheSizeTheFirstLeft()
    {
        _ = _choices.ChooseTheNextWindowSize();
        var chosen = _choices.WindowSizeInForce;

        var later = new PlayerSettings();
        var afterwards = new PlayerChoices(later);
        later.SetChoice(PlayerChoices.WindowSizeId, chosen);

        Assert.That(afterwards.WindowSize, Is.EqualTo(_choices.WindowSize));
    }
}
