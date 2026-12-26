// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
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
    private const int PixelSize = 6;

    /// <summary>What the layout the pack was written with says, and what the save over it says instead.</summary>
    private const string TheLabelItWasLoadedWith = "kept";

    private const string TheLabelItWasSavedWith = "saved over";

    /// <summary>
    /// Far longer than a save takes to reach the screen, and only ever reached when it never does: a passing
    /// test waits out the watcher's quiet window, the read and a handful of frames.
    /// </summary>
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(30);

    private static readonly NamespacedId Plain = new(SwitchScene.Plain);
    private static readonly NamespacedId Panel = new("testpack.themes:panel");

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

    [Test]
    public void SomethingWasSaved_WhenAnEditorSavesALayoutFile_ReachesTheScreenThatIsOpen()
    {
        using var scene = new SwitchScene(
            ReloadDefs.ThemesColoured(TheColourItWasLoadedWith),
            SwitchDefs.Texts,
            SwitchDefs.Fonts(),
            mostFramesAWarmingTakes: MostFrames,
            screenDefs: ReloadDefs.ScreensSaying(TheLabelItWasLoadedWith));
        scene.Switching.Begin(scene.Content.Switching(Plain, "en"), UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the first look is in use");
        var reload = scene.Reloading();
        var face = new FixedAdvanceFontFace();
        var tree = new WidgetTree(scene.Screens.Types);
        tree.Restyle(scene.Switching.InUse!.Theme);
        scene.Screens.Open(tree, Panel, face, PixelSize);
        tree.LayOut(80, 80);
        var screen = new ScreenReload(scene.Screens, Panel);
        using var watch = PackWatch.Over(SwitchScene.Pack, scene.PackFolder, TimeProvider.System);

        var saved = Stopwatch.StartNew();
        scene.Save("defs/screens.json", ReloadDefs.ScreensSaying(TheLabelItWasSavedWith));
        var onView = TheScreenTheFramesSettleOn(scene, reload, watch, screen, tree, face);

        Assert.Multiple(() =>
        {
            Assert.That(
                onView.TextOf(onView.WidgetOf("testpack.themes:label")).ToString(),
                Is.EqualTo(TheLabelItWasSavedWith));
            Assert.That(screen.Reloads, Is.EqualTo(1), "one tree built again went on view");
            TestContext.Out.WriteLine(
                FormattableString.Invariant(
                    $"the saved layout reached the open screen in {saved.ElapsedMilliseconds} ms"));
        });
    }

    [Test]
    public void SomethingWasSaved_WhenAnEditorSavesAMistakeAndThenFixesIt_ReportsBothToAnAgentAsJson()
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

        scene.Save("defs/themes.json", ReloadDefs.ThemesWithABackgroundOf("#not-a-colour"));
        var refused = TheReportTheFramesSettleOn(scene, reload, watch, run => run.TheLastFault is not null);
        scene.Save("defs/themes.json", ReloadDefs.ThemesColoured(TheColourItWasSavedWith));
        var fixedAgain = TheReportTheFramesSettleOn(scene, reload, watch, run => run.Reloads > 0);

        Assert.Multiple(() =>
        {
            var fault = refused.GetProperty("fault");
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo(SwitchScene.Pack));
            Assert.That(fault.GetProperty("path").GetString(), Is.EqualTo("defs/themes.json"));
            Assert.That(fault.GetProperty("line").GetInt32(), Is.GreaterThan(0));
            Assert.That(refused.GetProperty("reloads").GetInt32(), Is.Zero, "nothing reached the screen");
            Assert.That(
                refused.GetProperty("inUse").GetProperty("theme").GetString(),
                Is.EqualTo(SwitchScene.Plain),
                "and the look the mistake was turned away in favour of is still in use");
            Assert.That(fixedAgain.GetProperty("fault").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(fixedAgain.GetProperty("reloads").GetInt32(), Is.EqualTo(1));
        });
    }

    // The frame loop again, run until the report says what the save left: a mistake with its place, or
    // nothing wrong and one more reload on the screen. Answers the report as an agent reads it.
    private static JsonElement TheReportTheFramesSettleOn(
        SwitchScene scene, PresentationReload reload, PackWatch watch, Func<PresentationReload, bool> until)
    {
        if (!SpinWait.SpinUntil(
            () =>
            {
                while (watch.TryTakeEdit(out _))
                {
                    reload.SomethingWasSaved();
                }

                reload.BeginWhatIsDue(Plain, "en", UiScale.One);
                scene.Frame();
                reload.TakeWhatTheReadLeft();
                return until(reload);
            },
            GiveUpAfter))
        {
            throw new TimeoutException("The save never came to what the run reports.");
        }

        using var output = new MemoryStream();
        PresentationReloadJson.Write(reload, output);
        using var read = JsonDocument.Parse(output.ToArray());
        return read.RootElement.Clone();
    }

    // The same frame loop with a screen open over it: a frame that takes a new set starts the build of that
    // screen again, and a later frame binds the tree the build left and draws that from then on.
    private static WidgetTree TheScreenTheFramesSettleOn(
        SwitchScene scene,
        PresentationReload reload,
        PackWatch watch,
        ScreenReload screen,
        WidgetTree onView,
        IFontFace face)
    {
        var showing = onView;
        if (!SpinWait.SpinUntil(
            () =>
            {
                while (watch.TryTakeEdit(out _))
                {
                    reload.SomethingWasSaved();
                }

                reload.BeginWhatIsDue(Plain, "en", UiScale.One);
                if (scene.Frame())
                {
                    screen.Begin(showing, face, PixelSize);
                }

                if (screen.PutOnViewWhatWasBuilt() is not { } built)
                {
                    return false;
                }

                built.Restyle(scene.Switching.InUse!.Theme);
                built.LayOut(80, 80);
                showing = built;
                return true;
            },
            GiveUpAfter))
        {
            throw new TimeoutException("The saved layout never reached the open screen.");
        }

        return showing;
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
