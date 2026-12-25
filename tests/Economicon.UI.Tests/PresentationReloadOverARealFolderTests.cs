// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.HotReload;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A real save in a real pack folder reaching a running screen, through the watcher the engine already ships
/// (<see cref="PackWatch"/>) and the reload that reads what it reports: the whole way a modder's edit travels
/// in mod-development mode (work/m5-mod-dev-mode/goal.md, <i>Screens, themes and text reload live</i>). These
/// wait on the file system, so they are slow and run in the full check; how long the way takes on the owner's
/// own PC is measured where every other timing of this goal is.
/// </summary>
[Category("Slow")]
public class PresentationReloadOverARealFolderTests
{
    private const int MostFrames = 60;

    /// <summary>
    /// Far longer than a save takes to reach the screen, and only ever reached when it never does: a passing
    /// test waits out the watcher's quiet window, the read and a handful of frames.
    /// </summary>
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(30);

    private static readonly NamespacedId Plain = new(SwitchScene.Plain);

    private static Rgba TheColourItWasLoadedWith => new(16, 24, 32, 255);

    private static Rgba TheColourItWasSavedWith => new(200, 60, 40, 255);

    [Test]
    public void SomethingWasSaved_WhenAnEditorSavesTheThemeFile_ReachesTheRunningScreen()
    {
        using var scene = new SwitchScene(
            ReloadDefs.ThemesColoured(TheColourItWasLoadedWith),
            SwitchDefs.Texts,
            SwitchDefs.Fonts(),
            mostFramesAWarmingTakes: MostFrames);
        scene.Switching.Begin(scene.Content.Switching(Plain, "en"), UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the first look is in use");
        var reload = scene.Reloading();
        using var watch = PackWatch.Over(SwitchScene.Pack, scene.PackFolder, TimeProvider.System);

        var saved = Stopwatch.StartNew();
        scene.Save("defs/themes.json", ReloadDefs.ThemesColoured(TheColourItWasSavedWith));
        var colour = ColourTheFramesSettleOn(scene, reload, watch);

        Assert.Multiple(() =>
        {
            Assert.That(colour, Is.EqualTo(TheColourItWasSavedWith));
            Assert.That(reload.SavesSeen, Is.GreaterThan(0), "the watcher reported the save");
            TestContext.Out.WriteLine(
                FormattableString.Invariant($"the save reached the screen in {saved.ElapsedMilliseconds} ms"));
        });
    }

    // The frame loop a game in mod-development mode runs: take whatever the watcher has settled, start the
    // read it is waiting for, and move the switch along. Answers the colour the screen ends up drawn in.
    // Spins, then yields, then waits on the clock, so the core is free for the game the owner is playing.
    private static Rgba? ColourTheFramesSettleOn(SwitchScene scene, PresentationReload reload, PackWatch watch)
    {
        if (!SpinWait.SpinUntil(() => TheSavedColourIsOnScreen(scene, reload, watch), GiveUpAfter))
        {
            throw new TimeoutException("The save never reached the screen.");
        }

        return TheColourItWasSavedWith;
    }

    private static bool TheSavedColourIsOnScreen(
        SwitchScene scene, PresentationReload reload, PackWatch watch)
    {
        while (watch.TryTakeEdit(out _))
        {
            reload.SomethingWasSaved();
        }

        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.Frame();
        return scene.Switching.InUse is { } set
            && set.Theme.Style(set.Theme.StyleOf(WidgetTree.Table, null)).Background == TheColourItWasSavedWith;
    }
}
