// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Reloading the look and the wording of a running screen from the pack folder they were loaded from, which
/// is what a modder saving a file in mod-development mode sets off (work/m5-mod-dev-mode/goal.md, T2). The
/// read runs off the frame thread, one frame puts the whole new look and the whole new wording in use, what
/// the player was doing on the screen survives it, and a saved mistake changes nothing and says where it is.
/// </summary>
public class PresentationReloadTests
{
    private const int MostFrames = 60;
    private const int RowHeight = 10;
    private const int ScrolledTo = 30;
    private const string Typed = "half a command";

    private static readonly NamespacedId Plain = new(SwitchScene.Plain);
    private static readonly NamespacedId Line = new("testpack.themes:line");

    private static Rgba TheColourItWasLoadedWith => new(16, 24, 32, 255);

    private static Rgba TheColourItWasSavedWith => new(200, 60, 40, 255);

    /// <summary>What the second pack styles the same slot, which only wins when it is read last.</summary>
    private static Rgba TheColourTheModWouldWin => new(40, 200, 60, 255);

    [Test]
    public void BeginWhatIsDue_AfterAThemeFileWasSaved_ReadsItOffTheFrameThreadAndPutsItInUseInOneFrame()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        var wasInUse = scene.Switching.InUse;
        var frameThread = Environment.CurrentManagedThreadId;

        scene.Save("defs/themes.json", ReloadDefs.ThemesColoured(TheColourItWasSavedWith));
        reload.SomethingWasSaved();
        var began = reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        var frames = SwitchesAfterKeeping(scene, wasInUse);

        Assert.Multiple(() =>
        {
            Assert.That(began, Is.True, "a save was waiting to be read");
            Assert.That(frames, Is.GreaterThan(0), "one frame put the whole new look in use");
            Assert.That(TableColourOf(scene.Switching.InUse!), Is.EqualTo(TheColourItWasSavedWith));
            Assert.That(reload.Reads, Is.EqualTo(1));
            Assert.That(
                scene.ThreadTheLoadRanOn, Is.Not.EqualTo(frameThread), "the packs were read off the frame");
        });
    }

    [Test]
    public void BeginWhatIsDue_AfterATextFileWasSaved_PutsTheNewWordingInUseWithTheFrameThatTakesTheLook()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        var label = new TextWidget(string.Empty, new BoxFontFace(), pixelSize: 8);
        var bound = new BoundValues<GaugeView>(new GaugeView());
        bound.Says(label, scene.Texts, Line);
        Assert.That(label.Text, Is.EqualTo("abc"), "the wording the pack was loaded with");

        scene.Save("defs/texts.json", ReloadDefs.TextsWording("reworded by a save"));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        var wordedAfterTheRead = Worded(bound, label);
        var frames = scene.FramesUntilItSwitches(MostFrames);
        var wordedAfterTheSwap = Worded(bound, label);

        Assert.Multiple(() =>
        {
            Assert.That(frames, Is.GreaterThan(0), "the switch finished");
            Assert.That(wordedAfterTheRead, Is.EqualTo("abc"), "the read alone changes no wording on screen");
            Assert.That(wordedAfterTheSwap, Is.EqualTo("reworded by a save"));
        });
    }

    [Test]
    public void BeginWhatIsDue_AcrossAReload_LeavesFocusTheScrollPositionAndTypedTextAsTheyWere()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        var screen = ScreenBeingUsed(scene);

        scene.Save("defs/themes.json", ReloadDefs.ThemesColoured(TheColourItWasSavedWith));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the switch finished");
        screen.Tree.Restyle(scene.Switching.InUse!.Theme);

        Assert.Multiple(() =>
        {
            Assert.That(screen.Tree.Focused, Is.EqualTo(screen.Field), "the widget the player was in");
            Assert.That(screen.Tree.ScrollOffsetOf(screen.Scroll), Is.EqualTo(ScrolledTo));
            Assert.That(screen.Tree.StateOf<TextFieldWidget>(screen.Field).Editable.Text.ToString(), Is.EqualTo(Typed));
            Assert.That(
                screen.Tree.StyleOf(screen.Table).Background,
                Is.EqualTo(TheColourItWasSavedWith),
                "and the screen is drawn in the look that was saved");
        });
    }

    [Test]
    public void BeginWhatIsDue_AfterAValueThatIsNoColourWasSaved_ChangesNothingAndNamesThePackFileAndLine()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        var wasInUse = scene.Switching.InUse;

        scene.Save("defs/themes.json", ReloadDefs.ThemesWithABackgroundOf("#not-a-colour"));
        scene.Save("defs/texts.json", ReloadDefs.TextsWording("a wording saved beside the mistake"));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        var switched = scene.Frame();

        var fault = scene.Switching.Faults.Single();
        Assert.Multiple(() =>
        {
            Assert.That(switched, Is.False);
            Assert.That(scene.Switching.State, Is.EqualTo(SwitchState.Refused));
            Assert.That(scene.Switching.InUse, Is.SameAs(wasInUse), "the look already in use stays in use");
            Assert.That(WordingInUse(scene), Is.EqualTo("abc"), "and the wording saved beside it is not taken");
            Assert.That(fault.Where.Pack, Is.EqualTo(SwitchScene.Pack));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/themes.json"));
            Assert.That(fault.Where.Line, Is.GreaterThan(0));
            Assert.That(fault.Message, Does.Contain("not-a-colour"));
        });
    }

    [Test]
    public void BeginWhatIsDue_AfterAMistakeWasFixed_PutsTheFixedLookInUseAndReportsNoFault()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        scene.Save("defs/themes.json", ReloadDefs.ThemesWithABackgroundOf("#not-a-colour"));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.Frame(), Is.False, "the mistake was refused");

        scene.Save("defs/themes.json", ReloadDefs.ThemesColoured(TheColourItWasSavedWith));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        var frames = scene.FramesUntilItSwitches(MostFrames);

        Assert.Multiple(() =>
        {
            Assert.That(frames, Is.GreaterThan(0));
            Assert.That(TableColourOf(scene.Switching.InUse!), Is.EqualTo(TheColourItWasSavedWith));
            Assert.That(scene.Switching.Faults, Is.Empty, "the fault is gone once the file is fixed");
        });
    }

    [Test]
    public void BeginWhatIsDue_AfterTheThemeInUseWasSavedAway_ChangesNothingAndSaysWhichThemeIsGone()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        var wasInUse = scene.Switching.InUse;

        scene.Save("defs/themes.json", ReloadDefs.ThemesUnderAnotherId);
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        var switched = scene.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(switched, Is.False, "and no exception was thrown into the frame");
            Assert.That(scene.Switching.InUse, Is.SameAs(wasInUse));
            Assert.That(scene.Switching.Faults.Single().Message, Does.Contain(SwitchScene.Plain));
        });
    }

    [Test]
    public void BeginWhatIsDue_WhileAReadIsRunning_StartsNothingAndFoldsTheSavesIntoTheReadAfterIt()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        scene.Save("defs/themes.json", ReloadDefs.ThemesColoured(TheColourItWasSavedWith));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);

        reload.SomethingWasSaved();
        reload.SomethingWasSaved();
        var beganASecond = reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the first read finished");
        var beganAfterwards = reload.BeginWhatIsDue(Plain, "en", UiScale.One);

        Assert.Multiple(() =>
        {
            Assert.That(beganASecond, Is.False, "a read was already running");
            Assert.That(beganAfterwards, Is.True, "the two saves waited for it");
            Assert.That(reload.SavesSeen, Is.EqualTo(3));
            Assert.That(reload.Reads, Is.EqualTo(3), "and they folded into the one read after it");
        });
    }

    [Test]
    public void BeginWhatIsDue_WithNoSaveWaiting_StartsNothing()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);

        var began = reload.BeginWhatIsDue(Plain, "en", UiScale.One);

        Assert.Multiple(() =>
        {
            Assert.That(began, Is.False);
            Assert.That(reload.Reads, Is.Zero);
            Assert.That(reload.SavesSeen, Is.Zero);
        });
    }

    [Test]
    public void BeginWhatIsDue_AfterAReadTheLookWasRefusedIn_LeavesNoWordingWaitingForALaterSwap()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);

        scene.Save("defs/themes.json", ReloadDefs.ThemesNamingAnIconNothingHolds);
        scene.Save("defs/texts.json", ReloadDefs.TextsWording("a wording the refused read also carried"));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.Frame(), Is.False, "the read was refused");

        Assert.Multiple(() =>
        {
            Assert.That(scene.Switching.Faults, Is.Not.Empty);
            Assert.That(
                scene.Texts.PutWhatWasPreparedInUse(),
                Is.False,
                "a refused read leaves no wording for a later switch to put in use");
            Assert.That(WordingInUse(scene), Is.EqualTo("abc"));
        });
    }

    [Test]
    public void BeginWhatIsDue_WithASecondPackTheLoadOrderPutsFirst_ReadsThePacksInThatOrderAgain()
    {
        // A load that fell back to ordering by ID would read the mod last and leave its colour on screen.
        using var scene = new SwitchScene(
            ReloadDefs.ThemesColoured(TheColourItWasLoadedWith),
            SwitchDefs.Texts,
            SwitchDefs.Fonts(),
            mostFramesAWarmingTakes: MostFrames,
            modThemeDefs: ReloadDefs.ModThemesColoured(TheColourTheModWouldWin));
        var reload = FirstLookOf(scene);

        scene.Save("defs/themes.json", ReloadDefs.ThemesColoured(TheColourItWasSavedWith));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        var frames = scene.FramesUntilItSwitches(MostFrames);

        Assert.Multiple(() =>
        {
            Assert.That(frames, Is.GreaterThan(0), "the reload reached the screen");
            Assert.That(TableColourOf(scene.Switching.InUse!), Is.EqualTo(TheColourItWasSavedWith));
        });
    }

    [Test]
    public void TakeWhatTheReadLeft_AfterAReadWasRefused_KeepsThePackFileAndLineForTheToolsToShow()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);

        scene.Save("defs/themes.json", ReloadDefs.ThemesWithABackgroundOf("#not-a-colour"));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.Frame(), Is.False, "the read was refused");
        var moved = reload.TakeWhatTheReadLeft();

        var fault = reload.TheLastFault!;
        Assert.Multiple(() =>
        {
            Assert.That(moved, Is.True, "what the tools are to show moved");
            Assert.That(fault.Where.Pack, Is.EqualTo(SwitchScene.Pack));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/themes.json"));
            Assert.That(fault.Where.Line, Is.GreaterThan(0));
            Assert.That(fault.Message, Does.Contain("not-a-colour"));
            Assert.That(reload.Reloads, Is.Zero, "and no read reached the screen");
            Assert.That(
                reload.TakeWhatTheReadLeft(),
                Is.False,
                "and the frames after it have nothing new to show");
        });
    }

    [Test]
    public void TakeWhatTheReadLeft_AfterTheFileWasFixed_ClearsTheFaultAndCountsTheReload()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        scene.Save("defs/themes.json", ReloadDefs.ThemesWithABackgroundOf("#not-a-colour"));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.Frame(), Is.False, "the mistake was refused");
        Assert.That(reload.TakeWhatTheReadLeft(), Is.True, "and it is being shown");

        scene.Save("defs/themes.json", ReloadDefs.ThemesColoured(TheColourItWasSavedWith));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the fixed look reached the screen");
        var moved = reload.TakeWhatTheReadLeft();

        Assert.Multiple(() =>
        {
            Assert.That(moved, Is.True, "the message the tools were showing moved");
            Assert.That(reload.TheLastFault, Is.Null, "a read that went into use clears it");
            Assert.That(reload.Reloads, Is.EqualTo(1));
        });
    }

    [Test]
    public void TakeWhatTheReadLeft_WhileTheReadIsStillRunning_LeavesTheFaultOfTheReadBeforeIt()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        scene.Save("defs/themes.json", ReloadDefs.ThemesWithABackgroundOf("#not-a-colour"));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        _ = scene.Frame();
        Assert.That(reload.TakeWhatTheReadLeft(), Is.True);

        scene.Save("defs/themes.json", ReloadDefs.ThemesColoured(TheColourItWasSavedWith));
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        var moved = reload.TakeWhatTheReadLeft();

        Assert.Multiple(() =>
        {
            Assert.That(moved, Is.False, "nothing is known of the read under way");
            Assert.That(
                reload.TheLastFault,
                Is.Not.Null,
                "so the tools go on showing the mistake until the read that fixes it is in use");
        });
    }

    [Test]
    public void BeginWhatIsDue_AfterAReadWasRefused_WritesOneLogLineNamingThePackFileLineAndReason()
    {
        var lines = new MemoryStream();
        using (var scene = Scene(lines))
        {
            var reload = FirstLookOf(scene);
            scene.Save("defs/themes.json", ReloadDefs.ThemesWithABackgroundOf("#not-a-colour"));
            reload.SomethingWasSaved();
            reload.BeginWhatIsDue(Plain, "en", UiScale.One);
            scene.WaitForTheLoad();
            _ = scene.Frame();
        }

        var refusal = LoggedLines.Of(lines)
            .Single(line => line.Contains("refused", StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(refusal, Does.Contain(SwitchScene.Pack + "/defs/themes.json:"));
            Assert.That(refusal, Does.Contain("not-a-colour"), "the reason it was refused for");
        });
    }

    private static SwitchScene Scene(Stream? lines = null) =>
        new(
            ReloadDefs.ThemesColoured(TheColourItWasLoadedWith),
            SwitchDefs.Texts,
            SwitchDefs.Fonts(),
            lines,
            mostFramesAWarmingTakes: MostFrames);

    // The look a run is in before a modder saves anything, and the reload watching the folder it came from.
    private static PresentationReload FirstLookOf(SwitchScene scene)
    {
        scene.Switching.Begin(scene.Content.Switching(Plain, "en"), UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the first look is in use");
        Assert.That(
            TableColourOf(scene.Switching.InUse!),
            Is.EqualTo(TheColourItWasLoadedWith),
            "and it is the look the pack was written with");
        return scene.Reloading();
    }

    private static Rgba? TableColourOf(PresentationSet set) =>
        set.Theme.Style(set.Theme.StyleOf(WidgetTree.Table, null)).Background;

    private static string WordingInUse(SwitchScene scene)
    {
        var label = new TextWidget(string.Empty, new BoxFontFace(), pixelSize: 8);
        new BoundValues<GaugeView>(new GaugeView()).Says(label, scene.Texts, Line);
        return label.Text;
    }

    private static string Worded(BoundValues<GaugeView> bound, TextWidget label)
    {
        bound.Reword();
        return label.Text;
    }

    // A screen a player is in the middle of using: a table scrolled down inside a scroll holder, and a text
    // field that holds the focus with half a line typed into it.
    private static RunningScreen ScreenBeingUsed(SwitchScene scene)
    {
        var tree = new WidgetTree();
        tree.Restyle(scene.Switching.InUse!.Theme);
        // Every child of a widget is added together, so the holders come first and the table after them.
        var scroll = tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Grow = 1 });
        var field = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.TextField),
            new WidgetLayout { Width = 80, Height = RowHeight },
            new TextFieldWidget(new FixedAdvanceFontFace(), 6));
        var rows = new string[16];
        Array.Fill(rows, "cell");
        var table = tree.Add(
            scroll,
            tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Width = 80, Height = 40 },
            new TableWidget(new WrittenRows([rows]), [80], RowHeight, new FixedAdvanceFontFace(), 6));
        tree.LayOut(80, 80);
        tree.ScrollTo(scroll, ScrolledTo);
        tree.Focus(field);
        tree.StateOf<TextFieldWidget>(field).Editable.Insert(Typed);
        return new RunningScreen(tree, scroll, table, field);
    }

    // Drives frames until the switch swaps, checking that every frame before it still draws the old set.
    private static int SwitchesAfterKeeping(SwitchScene scene, PresentationSet? old)
    {
        for (var frame = 1; frame <= MostFrames; frame++)
        {
            if (scene.Frame())
            {
                return frame;
            }

            Assert.That(scene.Switching.InUse, Is.SameAs(old), "the old look stays on screen while it warms");
        }

        Assert.Fail("the reload never reached the screen.");
        return 0;
    }

    private sealed record RunningScreen(WidgetTree Tree, int Scroll, int Table, int Field);
}
