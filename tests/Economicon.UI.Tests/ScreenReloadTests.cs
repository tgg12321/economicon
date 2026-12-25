// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Building a screen again from a layout file saved while that screen was open, which is what a modder in
/// mod-development mode sees after the look and the wording (work/m5-mod-dev-mode/goal.md, T3). The widgets
/// are built off the frame thread, one frame puts the tree built again on view, what the player was doing on
/// the widgets the edit left alone survives it, and a layout with a mistake leaves the screen as it was.
/// </summary>
public class ScreenReloadTests
{
    private const int MostFrames = 60;
    private const int PixelSize = 6;
    private const int ScrolledTo = 30;
    private const string Typed = "half a command";
    private const string FirstLabel = "kept";
    private const string SavedLabel = "saved over";

    private static readonly NamespacedId Plain = new(SwitchScene.Plain);
    private static readonly NamespacedId Panel = new("testpack.themes:panel");

    private static Rgba TheColourItWasLoadedWith => new(16, 24, 32, 255);

    [Test]
    public void PutOnViewWhatWasBuilt_AfterALayoutFileWasSaved_ShowsTheChangedWidgetAndWasBuiltOffTheFrameThread()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        using var screen = ScreenOnView(scene);

        ALayoutIsSavedAndRead(scene, reload, ReloadDefs.ScreensSaying(SavedLabel));
        screen.BuildItAgain();
        var onView = screen.PutOnViewWhatWasBuilt();

        Assert.Multiple(() =>
        {
            Assert.That(onView, Is.Not.Null, "a tree built again went on view");
            Assert.That(LabelOf(onView!), Is.EqualTo(SavedLabel));
            Assert.That(
                screen.ThreadTheBuildRanOn,
                Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "and the widgets were built off the frame thread");
        });
    }

    [Test]
    public void PutOnViewWhatWasBuilt_AfterALayoutFileWasSaved_LeavesFocusTheScrollPositionAndTypedTextAsTheyWere()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        using var screen = ScreenOnView(scene);
        screen.UseIt();

        ALayoutIsSavedAndRead(scene, reload, ReloadDefs.ScreensSaying(SavedLabel));
        screen.BuildItAgain();
        var onView = screen.PutOnViewWhatWasBuilt()!;

        Assert.Multiple(() =>
        {
            Assert.That(
                onView.IdOf(onView.Focused),
                Is.EqualTo("testpack.themes:entry"),
                "the widget the player was in");
            Assert.That(onView.ScrollOffsetOf(onView.WidgetOf("testpack.themes:scroll")), Is.EqualTo(ScrolledTo));
            Assert.That(
                onView.StateOf<TextFieldWidget>(onView.WidgetOf("testpack.themes:entry")).Editable.Text.ToString(),
                Is.EqualTo(Typed));
            Assert.That(LabelOf(onView), Is.EqualTo(SavedLabel), "and the saved layout is what is on view");
        });
    }

    [Test]
    public void PutOnViewWhatWasBuilt_AfterAnEditRemovedTheFieldTheFocusWasIn_LosesWhatItKeptAndReportsNoFault()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        using var screen = ScreenOnView(scene);
        screen.UseIt();

        ALayoutIsSavedAndRead(scene, reload, ReloadDefs.ScreensWithNoField);
        screen.BuildItAgain();
        var onView = screen.PutOnViewWhatWasBuilt()!;

        Assert.Multiple(() =>
        {
            Assert.That(onView.WidgetOf("testpack.themes:entry"), Is.EqualTo(WidgetTree.NoWidget), "the field is gone");
            Assert.That(onView.Focused, Is.EqualTo(WidgetTree.NoWidget), "and nothing holds the keyboard");
            Assert.That(scene.Switching.Faults, Is.Empty, "and nothing was reported about it");
            Assert.That(
                onView.ScrollOffsetOf(onView.WidgetOf("testpack.themes:scroll")),
                Is.EqualTo(ScrolledTo),
                "while the widget the edit left alone kept its own");
        });
    }

    [Test]
    public void BeginWhatIsDue_AfterALayoutNamingAKindNothingHasWasSaved_LeavesTheScreenAsItWasAndNamesThePackFileAndLine()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        using var screen = ScreenOnView(scene);
        screen.UseIt();

        scene.Save("defs/screens.json", ReloadDefs.ScreensNamingAKindNothingHas);
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        var switched = scene.Frame();

        var fault = scene.Switching.Faults.Single();
        Assert.Multiple(() =>
        {
            Assert.That(switched, Is.False, "no frame took a new set");
            Assert.That(LabelOf(screen.Tree), Is.EqualTo(FirstLabel), "the screen on view is the one that was built");
            Assert.That(screen.Tree.Focused, Is.EqualTo(screen.Tree.WidgetOf("testpack.themes:entry")));
            Assert.That(fault.Where.Pack, Is.EqualTo(SwitchScene.Pack));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/screens.json"));
            Assert.That(fault.Where.Line, Is.GreaterThan(0));
            Assert.That(fault.Message, Does.Contain("no-such-kind"));
        });
    }

    [Test]
    public void PutOnViewWhatWasBuilt_WithNothingBuilt_AnswersNothing()
    {
        using var scene = Scene();
        FirstLookOf(scene);
        using var screen = ScreenOnView(scene);

        Assert.That(screen.PutOnViewWhatWasBuilt(), Is.Null);
    }

    [Test]
    public void Begin_WhileABuildIsUnderWay_StartsNoSecondOne()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        using var screen = ScreenOnView(scene);

        ALayoutIsSavedAndRead(scene, reload, ReloadDefs.ScreensSaying(SavedLabel));
        screen.BuildItAgain();

        Assert.That(screen.Reloading.Begin(screen.Tree, screen.Face, PixelSize), Is.False);
    }

    [Test]
    public void Begin_AfterAnEditTookTheScreenAway_BuildsNothingAndLeavesItOnView()
    {
        using var scene = Scene();
        var reload = FirstLookOf(scene);
        using var screen = ScreenOnView(scene);

        ALayoutIsSavedAndRead(scene, reload, ReloadDefs.ScreensUnderAnotherId);

        Assert.Multiple(() =>
        {
            Assert.That(screen.Reloading.Begin(screen.Tree, screen.Face, PixelSize), Is.False);
            Assert.That(LabelOf(screen.Tree), Is.EqualTo(FirstLabel), "and the screen stays as it was");
        });
    }

    private static SwitchScene Scene() =>
        new(
            ReloadDefs.ThemesColoured(TheColourItWasLoadedWith),
            SwitchDefs.Texts,
            SwitchDefs.Fonts(),
            mostFramesAWarmingTakes: MostFrames,
            screenDefs: ReloadDefs.ScreensSaying(FirstLabel));

    // The look a run is in before a modder saves anything, and the reload watching the folder it came from.
    private static PresentationReload FirstLookOf(SwitchScene scene)
    {
        scene.Switching.Begin(scene.Content.Switching(Plain, "en"), UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the first look is in use");
        return scene.Reloading();
    }

    // Saves a layout file over the pack's own and drives the read of it all the way into use, which is the
    // frame the library holds the saved layout from.
    private static void ALayoutIsSavedAndRead(SwitchScene scene, PresentationReload reload, string screenDefs)
    {
        scene.Save("defs/screens.json", screenDefs);
        reload.SomethingWasSaved();
        reload.BeginWhatIsDue(Plain, "en", UiScale.One);
        scene.WaitForTheLoad();
        Assert.That(scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the read reached the screen");
        Assert.That(scene.Switching.Faults, Is.Empty, string.Join("; ", scene.Switching.Faults.Select(f => f.Message)));
    }

    private static string LabelOf(WidgetTree tree) =>
        tree.TextOf(tree.WidgetOf("testpack.themes:label")).ToString();

    private static ScreenUnderAReload ScreenOnView(SwitchScene scene) => new(scene);

    // The screen a modder is looking at: opened from the pack's own layout into a tree of the library's kinds,
    // with the reload that builds it again on a thread the test can wait for.
    private sealed class ScreenUnderAReload : IDisposable
    {
        private readonly SwitchScene _scene;
        private ThreadOfItsOwn? _background;
        private int _buildRanOn;

        internal ScreenUnderAReload(SwitchScene scene)
        {
            _scene = scene;
            Face = new FixedAdvanceFontFace();
            Tree = new WidgetTree(scene.Screens.Kinds);
            Tree.Restyle(scene.Switching.InUse!.Theme);
            scene.Screens.Open(Tree, Panel, Face, PixelSize);
            Tree.LayOut(80, 80);
            Reloading = new ScreenReload(
                scene.Screens,
                Panel,
                work => _background = new ThreadOfItsOwn(
                    () =>
                    {
                        Volatile.Write(ref _buildRanOn, Environment.CurrentManagedThreadId);
                        work();
                    }));
        }

        internal WidgetTree Tree { get; private set; }

        internal IFontFace Face { get; }

        internal ScreenReload Reloading { get; }

        internal int ThreadTheBuildRanOn => Volatile.Read(ref _buildRanOn);

        /// <summary>Leaves the screen as a player in the middle of using it does.</summary>
        internal void UseIt()
        {
            Tree.ScrollTo(Tree.WidgetOf("testpack.themes:scroll"), ScrolledTo);
            Tree.Focus(Tree.WidgetOf("testpack.themes:entry"));
            Tree.StateOf<TextFieldWidget>(Tree.WidgetOf("testpack.themes:entry")).Editable.Insert(Typed);
        }

        /// <summary>Starts the build and waits for it, which the frame thread never does.</summary>
        internal void BuildItAgain()
        {
            Assert.That(Reloading.Begin(Tree, Face, PixelSize), Is.True, "the build started");
            _background!.Join();
            _background = null;
        }

        internal WidgetTree? PutOnViewWhatWasBuilt()
        {
            var built = Reloading.PutOnViewWhatWasBuilt();
            if (built is not null)
            {
                built.Restyle(_scene.Switching.InUse!.Theme);
                built.LayOut(80, 80);
                Tree = built;
            }

            return built;
        }

        public void Dispose() => _background?.Join();
    }
}
