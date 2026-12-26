// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Platform.Tests;

/// <summary>
/// The one switch that puts a game into mod-development mode: off until something turns it on, turned on by
/// a game's own settings as well as by its launch line, and reaching whoever reads it at the next start
/// (work/m5-mod-dev-mode/plan.json, T1).
/// </summary>
internal sealed class ModDevelopmentModeTests
{
    private static readonly string[] OffAndOn = ["off", "on"];

    private PlayerSettings _settings = null!;

    [SetUp]
    public void SetUp() => _settings = new PlayerSettings();

    [Test]
    public void IsOn_OverASettingsRegistryNothingHasTouched_IsOff()
    {
        var mode = new ModDevelopmentMode(_settings);

        Assert.That(mode.IsOn, Is.False, "a player who never asked for the mode gets the game as it ships");
    }

    [Test]
    public void TurnOn_WhatAGamesSettingsScreenCalls_TurnsItOnFromTheNextStart()
    {
        var mode = new ModDevelopmentMode(_settings);

        var effect = mode.TurnOn();

        Assert.Multiple(() =>
        {
            Assert.That(mode.IsOn, Is.True);
            Assert.That(
                effect,
                Is.EqualTo(SettingEffect.AtTheNextStart),
                "the tools' packs join the load order where a program composes, which has already happened");
        });
    }

    [Test]
    public void SetChoice_TheIdTheSavedFileAndEconNameTheModeBy_TurnsItOn()
    {
        var mode = new ModDevelopmentMode(_settings);

        var effect = _settings.SetChoice(ModDevelopmentMode.SettingId, "on");

        Assert.Multiple(() =>
        {
            Assert.That(mode.IsOn, Is.True, "the ID is the one a saved file and econ set the mode by");
            Assert.That(effect, Is.EqualTo(SettingEffect.AtTheNextStart));
        });
    }

    [Test]
    public void List_ARegistryTheModeWasDeclaredOver_HoldsItAsAChoiceOfOffAndOn()
    {
        _ = new ModDevelopmentMode(_settings);

        var declared = _settings.List().Single(setting => setting.Id == ModDevelopmentMode.SettingId);

        Assert.Multiple(() =>
        {
            Assert.That(declared.Kind, Is.EqualTo(SettingKind.Choice));
            Assert.That(declared.Options, Is.EqualTo(OffAndOn));
            Assert.That(declared.Effect, Is.EqualTo(SettingEffect.AtTheNextStart));
        });
    }
}
