// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Platform.Tests;

/// <summary>
/// The player's choice of graphics driver as a saved setting: what it is declared over, what it hands a host,
/// and what a saved driver this system no longer offers leaves it standing at
/// (work/gpu-driver-choice/plan.json, T5).
/// </summary>
/// <remarks>
/// Nothing here starts an App or opens a device: the whole point of the setting is that a game has the choice
/// in hand before a host exists, so every test here declares it over a registry of its own with no SDL running.
/// </remarks>
internal sealed class GpuDriverSettingTests
{
    // A driver SDL has no backend for, which is what a file written on another machine can carry.
    private const string NoSuchDriver = "no-such-driver";

    private static readonly Display OneScreen = new("A screen", new WindowPlace(0, 0, 1920, 1080));

    private string _folderPath = null!;
    private PlayerFolder _folder = null!;
    private MemoryStream _lines = null!;
    private JsonLinesLog _log = null!;
    private JsonLinesLogger _logger = null!;

    [SetUp]
    public void MakeAPlayerFolderOfItsOwn()
    {
        _folderPath = Path.Combine(
            Path.GetTempPath(), FormattableString.Invariant($"economicon-gpu-driver-{Guid.NewGuid():N}"));
        _folder = PlayerFolder.At(_folderPath);
        _lines = new MemoryStream();
        _log = new JsonLinesLog(_lines, world: 0, LogLevel.Information);
        _logger = _log.CreateLogger("economicon.settings");
    }

    [TearDown]
    public void RemoveThatFolder()
    {
        _log.Dispose();
        _lines.Dispose();
        if (Directory.Exists(_folderPath))
        {
            Directory.Delete(_folderPath, recursive: true);
        }
    }

    [Test]
    public void Declare_OverAFreshRegistry_OffersEveryDriverThisSystemHasBehindTheSystemsOwnPick()
    {
        var settings = new PlayerSettings();

        var driver = GpuDriverSetting.Declare(settings, App.GpuDrivers);

        string[] everyOption = [GpuDriverSetting.TheSystemsOwnPick, .. App.GpuDrivers];
        var declared = settings.List().Single(setting => setting.Id == GpuDriverSetting.Id);
        Assert.Multiple(() =>
        {
            Assert.That(declared.Options, Is.EqualTo(everyOption));
            Assert.That(declared.Kind, Is.EqualTo(SettingKind.Choice));
            Assert.That(declared.ChosenOption, Is.EqualTo(GpuDriverSetting.TheSystemsOwnPick));
            Assert.That(declared.DefaultOption, Is.EqualTo(GpuDriverSetting.TheSystemsOwnPick));
            Assert.That(
                declared.Effect,
                Is.EqualTo(SettingEffect.AtTheNextStart),
                "SDL takes the driver when the device is created, which a running game is past");
            Assert.That(
                driver.Chosen,
                Is.Null,
                "a player who chose nothing leaves the driver to the engine's own order");
        });
    }

    // The option that stands for no choice is a name of the engine's own, so a backend SDL names must never
    // be able to collide with it: a driver really called "automatic" would be unchoosable.
    [Test]
    public void TheSystemsOwnPick_AmongTheDriversSdlOffers_IsNoDriversOwnName() =>
        Assert.That(App.GpuDrivers, Does.Not.Contain(GpuDriverSetting.TheSystemsOwnPick));

    // What econ does on a machine where SDL will not load at all: nothing can name a driver there, and the
    // player's other settings must still be readable rather than failing with the driver list
    // (Economicon.Cli.WithoutSdl.Tests).
    [Test]
    public void Declare_WhereNothingCanNameADriver_StandsAloneAtTheSystemsOwnPick()
    {
        var settings = new PlayerSettings();

        var driver = GpuDriverSetting.Declare(settings, []);

        var declared = settings.List().Single(setting => setting.Id == GpuDriverSetting.Id);
        Assert.Multiple(() =>
        {
            Assert.That(declared.Options, Is.EqualTo(new[] { GpuDriverSetting.TheSystemsOwnPick }));
            Assert.That(driver.Chosen, Is.Null);
        });
    }

    [Test]
    public void Set_ToADriverThisSystemOffers_IsHandedToTheHostAndSaysItActsAtTheNextStart()
    {
        var settings = new PlayerSettings();
        var driver = GpuDriverSetting.Declare(settings, App.GpuDrivers);

        var effect = settings.SetChoice(GpuDriverSetting.Id, App.GpuDrivers[0]);

        Assert.Multiple(() =>
        {
            Assert.That(effect, Is.EqualTo(SettingEffect.AtTheNextStart));
            Assert.That(driver.Chosen, Is.EqualTo(App.GpuDrivers[0]));
        });
    }

    [Test]
    public void Declare_ThenAFileHoldingADriverThisSystemOffers_HandsThatDriverToTheHost()
    {
        TheFileHolds(App.GpuDrivers[0]);
        var settings = new PlayerSettings();

        var driver = GpuDriverSetting.Declare(settings, App.GpuDrivers);
        using var file = new SettingsFile(_folder, settings, _logger);

        Assert.That(driver.Chosen, Is.EqualTo(App.GpuDrivers[0]));
    }

    // A player's file carried from another machine, or one whose driver a system update took away: the game
    // still starts, on the order the engine names, and the file is left holding what the player chose in case
    // the driver comes back.
    [Test]
    public void Declare_ThenAFileHoldingADriverThisSystemDoesNotOffer_StaysAtTheSystemsOwnPickAndSaysWhyOnce()
    {
        TheFileHolds(NoSuchDriver);
        var settings = new PlayerSettings();

        var driver = GpuDriverSetting.Declare(settings, App.GpuDrivers);
        using (new SettingsFile(_folder, settings, _logger))
        {
            Assert.That(driver.Chosen, Is.Null, "a driver this system has no backend for is no choice at all");
        }

        Assert.Multiple(() =>
        {
            Assert.That(Logged(), Does.Contain(GpuDriverSetting.Id.ToString()));
            Assert.That(
                Occurrences(Logged(), "not one of its options"),
                Is.EqualTo(1),
                "the reason is said once and the start carries on");
            Assert.That(
                File.ReadAllText(_folder.File(SettingsFile.Name)),
                Does.Contain(NoSuchDriver),
                "the file keeps what the player chose");
        });
    }

    // The order a game follows: the choice is declared and read with nothing of SDL's running, so it is in
    // hand to hand the host, and the settings a host's displays are needed for are declared after it.
    [Test]
    public void Declare_BeforeAHostExists_HasTheChoiceInHandAndLeavesTheEnginesOwnSettingsDeclarable()
    {
        TheFileHolds(App.GpuDrivers[0]);
        var settings = new PlayerSettings();

        var driver = GpuDriverSetting.Declare(settings, App.GpuDrivers);
        using var file = new SettingsFile(_folder, settings, _logger);
        var chosen = driver.Chosen;
        _ = new EngineSettings(settings, [OneScreen]);

        Assert.Multiple(() =>
        {
            Assert.That(chosen, Is.EqualTo(App.GpuDrivers[0]));
            Assert.That(
                settings.List().Select(setting => setting.Id),
                Does.Contain(EngineSettings.DisplayId),
                "the engine's own settings are declared over the same registry after the host is up");
        });
    }

    private void TheFileHolds(string driver)
    {
        Directory.CreateDirectory(_folderPath);
        File.WriteAllText(
            _folder.File(SettingsFile.Name),
            $$$"""
            {"formatVersion":{{{SettingsFile.Format}}},"settings":{"{{{GpuDriverSetting.Id}}}":"{{{driver}}}"}}
            """);
    }

    private string Logged()
    {
        _log.Flush();
        return Encoding.UTF8.GetString(_lines.ToArray());
    }

    private static int Occurrences(string text, string said) =>
        text.Split(said, StringSplitOptions.None).Length - 1;
}
