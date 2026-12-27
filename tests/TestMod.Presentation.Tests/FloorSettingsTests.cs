// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Platform;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// A mod's own player settings, declared by the mod's presentation side through the same public registry the
/// engine declares its own through: listed, read, changed, saved and reset exactly as the engine's are, kept
/// in the file while the mod is away, and never reaching the world the sim ticks
/// (work/window-settings/plan.json, T6; goal.md, *Moddability* and *Never in the simulation*).
/// </summary>
internal sealed class FloorSettingsTests
{
    // One screen, so the engine's own settings can be declared beside the mod's in the same registry and the
    // listing a test reads holds both. A test here opens no window.
    private static readonly Display OneScreen = new("A screen", new WindowPlace(0, 0, 1920, 1080));

    // The mod's two readings, as the mod declares them. A screen reads them out of the listing; a test names
    // them, so that renaming one in the mod is a change the tests see.
    private const string Warmth = "warmth";
    private const string Trend = "trend";

    [Test]
    public void Declare_TheModsOwnSettings_ListsThemBesideTheEnginesWithWhatTheModDeclared()
    {
        var settings = new PlayerSettings();
        _ = new EngineSettings(settings, [OneScreen]);

        var floor = new FloorSettings(settings);

        var listed = settings.List();
        var rows = listed.Single(setting => setting.Id == FloorSettings.RowsShownId);
        var column = listed.Single(setting => setting.Id == FloorSettings.ColumnId);
        Assert.Multiple(() =>
        {
            Assert.That(
                listed.Select(setting => setting.Id),
                Does.Contain(EngineSettings.InterfaceScaleId),
                "the engine's settings and the mod's are in one listing");
            Assert.That(rows.Kind, Is.EqualTo(SettingKind.Whole));
            Assert.That(rows.Minimum, Is.EqualTo(1));
            Assert.That(rows.Maximum, Is.EqualTo(FloorModule.Height));
            Assert.That(rows.Value, Is.EqualTo(FloorModule.Height));
            Assert.That(rows.Effect, Is.EqualTo(SettingEffect.AtOnce));
            Assert.That(column.Kind, Is.EqualTo(SettingKind.Choice));
            Assert.That(column.Options, Is.EqualTo(new[] { Warmth, Trend }));
            Assert.That(column.ChosenOption, Is.EqualTo(Warmth));
            Assert.That(
                column.Effect,
                Is.EqualTo(SettingEffect.AtTheNextStart),
                "the ledger lays its table out once, so another reading needs another start");
            Assert.That(floor.RowsShown, Is.EqualTo(FloorModule.Height));
            Assert.That(floor.Column, Is.EqualTo(Warmth));
        });
    }

    [Test]
    public void Set_TheModsOwnSettings_ReachesTheModsReadingAndSaysWhenItTakesEffect()
    {
        var settings = new PlayerSettings();
        var floor = new FloorSettings(settings);

        var rows = settings.SetWhole(FloorSettings.RowsShownId, 2);
        var column = settings.SetChoice(FloorSettings.ColumnId, Trend);

        Assert.Multiple(() =>
        {
            Assert.That(floor.RowsShown, Is.EqualTo(2));
            Assert.That(floor.Column, Is.EqualTo(Trend));
            Assert.That(rows, Is.EqualTo(SettingEffect.AtOnce));
            Assert.That(column, Is.EqualTo(SettingEffect.AtTheNextStart));
        });
    }

    [Test]
    public void Reset_TheModsOwnSetting_PutsItBackAndLeavesItBackAtTheNextStart()
    {
        using var folder = TestFolder.Create();
        var where = PlayerFolder.At(folder.Path);
        TheRunBefore(where);

        var settings = new PlayerSettings();
        var floor = new FloorSettings(settings);
        using (var file = new SettingsFile(where, settings))
        {
            Assert.That(floor.RowsShown, Is.EqualTo(2), "what the run before left");
            settings.Reset(FloorSettings.RowsShownId);
            file.SaveAnyChange();
            file.WaitForTheSave();
        }

        var after = new PlayerSettings();
        var floorAfter = new FloorSettings(after);
        using var reread = new SettingsFile(where, after);

        Assert.Multiple(() =>
        {
            Assert.That(floor.RowsShown, Is.EqualTo(FloorModule.Height), "the reset reached the reading");
            Assert.That(floorAfter.RowsShown, Is.EqualTo(FloorModule.Height), "and is still in force");
            Assert.That(
                floorAfter.Column,
                Is.EqualTo(Trend),
                "the setting that was not reset is still what the player chose");
        });
    }

    [Test]
    public void Start_WithoutTheMod_KeepsItsSettingsAndHasThemInForceWhenTheModReturns()
    {
        using var folder = TestFolder.Create();
        var where = PlayerFolder.At(folder.Path);
        TheRunBefore(where);

        // A run with no mod loaded at all: nothing declares the mod's settings, and the run changes and saves
        // one of the engine's, which is what would drop the mod's choices if the file did not keep them.
        var withoutTheMod = new PlayerSettings();
        _ = new EngineSettings(withoutTheMod, [OneScreen]);
        using (var file = new SettingsFile(where, withoutTheMod))
        {
            Assert.That(
                withoutTheMod.List().Select(setting => setting.Id),
                Does.Not.Contain(FloorSettings.RowsShownId),
                "nothing declared the mod's settings, so nothing lists them");
            withoutTheMod.SetWhole(EngineSettings.InterfaceScaleId, 150);
            file.SaveAnyChange();
            file.WaitForTheSave();
        }

        var returned = new PlayerSettings();
        using var reread = new SettingsFile(where, returned);
        var floor = new FloorSettings(returned);

        Assert.Multiple(() =>
        {
            Assert.That(floor.RowsShown, Is.EqualTo(2), "the mod's settings took the value the file kept");
            Assert.That(floor.Column, Is.EqualTo(Trend));
        });
    }

    /// <summary>
    /// The goal's "Never in the simulation": the same world, ticked the same way, reaches the same state
    /// whatever the player has their settings at, because no simulation assembly can read them at all
    /// (<c>PresentationArchitectureTests</c>). Two runs over one module, one with every setting left alone
    /// and one with each set as far from its default as it goes, the graphics driver among them: a driver is
    /// chosen for the window a run draws into and never for the world it ticks
    /// (work/gpu-driver-choice/plan.json, T5).
    /// </summary>
    [Test]
    public void Advance_TwoRunsOfOneWorldWhosePlayerSettingsDiffer_GivesTheSameStateHash()
    {
        var left = HashAfterTicks(settings => { });
        var right = HashAfterTicks(settings =>
        {
            settings.SetWhole(EngineSettings.InterfaceScaleId, EngineSettings.LargestInterfaceScale);
            settings.SetChoice(EngineSettings.WindowModeId, "borderless-fullscreen");
            settings.SetChoice(GpuDriverSetting.Id, App.GpuDrivers[0]);
            settings.SetWhole(FloorSettings.RowsShownId, 1);
            settings.SetChoice(FloorSettings.ColumnId, Trend);
        });

        Assert.Multiple(() =>
        {
            Assert.That(right, Is.EqualTo(left));
            Assert.That(left, Is.Not.Zero, "the runs really did tick a world with state in it");
        });
    }

    // One run of the mod's floor over FloorModule.HashedEvery ticks, with the player's settings declared and
    // then set by `choose`, and the state the sim reached at the end.
    private static ulong HashAfterTicks(Action<PlayerSettings> choose)
    {
        var settings = new PlayerSettings();
        _ = new EngineSettings(settings, [OneScreen]);
        _ = GpuDriverSetting.Declare(settings, App.GpuDrivers);
        _ = new FloorSettings(settings);
        choose(settings);

        var time = TimeProvider.System;
        using var metrics = new MetricSampler(capacity: 1);
        using var jobs = new JobScheduler(threadCount: 1);
        var world = new WorldBuilder([new FloorModule()])
        {
            Seed = new WorldSeed(7),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),
            Jobs = jobs,
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
        }.Build();

        for (var tick = 0; tick < FloorModule.HashedEvery; tick++)
        {
            world.Advance();
        }

        return world.StateHashNow();
    }

    // A run that set both of the mod's settings over the player's folder and closed, as the player's last
    // session did.
    private static void TheRunBefore(PlayerFolder where)
    {
        var settings = new PlayerSettings();
        _ = new EngineSettings(settings, [OneScreen]);
        _ = new FloorSettings(settings);
        using var file = new SettingsFile(where, settings);
        settings.SetWhole(FloorSettings.RowsShownId, 2);
        settings.SetChoice(FloorSettings.ColumnId, Trend);
        file.SaveAnyChange();
        file.WaitForTheSave();
    }
}
