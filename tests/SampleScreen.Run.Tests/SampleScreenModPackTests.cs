// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleScreen.Presentation;
using SampleScreenPack;

namespace SampleScreen.Run.Tests;

/// <summary>
/// What the sample's data mod does to the screen, read back off the widget tree an agent reads (goal.md,
/// <i>A data mod restyles and extends it</i>): it patches the colours of the look the base pack declares,
/// puts a font of its own where the base pack's is, moves one widget to another container, adds widgets of
/// its own bound to the game's published lines, and adds a screen its own button opens. The mod carries no
/// code of any kind, so every one of these arrives as pack data.
/// </summary>
public sealed class SampleScreenModPackTests
{
    private const int Screen = 1920;

    private const string ModdedButton = "samplescreen.mod:about";

    private const string ModdedScreen = "samplescreen.mod:notes";

    private const string MovedWidget = "samplescreen:hold";

    private OpenedScreen _screen = null!;

    [SetUp]
    public void SetUp() =>
        _screen = new OpenedScreen(
            () => Assert.Fail("The screen ordered a step from a test that wired none."), modded: true);

    [TearDown]
    public void TearDown() => _screen.Dispose();

    [Test]
    public void Open_TheModdedScreen_HoldsTheMovedWidgetUnderTheContainerTheModNames()
    {
        DrawAFrame();

        using var tree = TreeJson.Of(_screen.View.Tree);
        Assert.That(
            TreeJson.WidgetNamed(tree, MovedWidget).GetProperty("parent").GetInt32(),
            Is.EqualTo(TreeJson.WidgetNamed(tree, "samplescreen:notes-tab").GetProperty("widget").GetInt32()),
            "the button the base pack wrote into the toolbar is under the second tab now");
    }

    /// <summary>
    /// The mod's own list is bound to the lines the simulation publishes, by the name the view model
    /// publishes them under: a pack with no code reads what the game publishes.
    /// </summary>
    [Test]
    public void Open_TheModdedScreen_HoldsTheModsOwnListShowingThePublishedLines()
    {
        DrawAFrame();
        using var firstTab = TreeJson.Of(_screen.View.Tree);
        var theBasesRows = TreeJson.Rows(TreeJson.WidgetNamed(firstTab, "samplescreen:lines"));

        ChooseTheSecondTab();

        using var tree = TreeJson.Of(_screen.View.Tree);
        var list = TreeJson.WidgetNamed(tree, "samplescreen.mod:extra-lines");
        var rows = TreeJson.Rows(list);
        Assert.Multiple(() =>
        {
            Assert.That(TreeJson.Kind(list), Is.EqualTo("engine:list"));
            Assert.That(TreeJson.RowTotal(list), Is.EqualTo(SampleScreenModule.DefaultLines));
            Assert.That(
                rows,
                Is.EqualTo(theBasesRows[..rows.Length]),
                "the same published rows the base screen's own list shows in the tab beside it, as many of "
                    + "them as the shorter box the mod gave this list has room for");
        });
    }

    [Test]
    public void Open_TheModdedScreen_SaysWhichScreenTheModsOwnButtonOpens()
    {
        DrawAFrame();

        using var tree = TreeJson.Of(_screen.View.Tree);
        Assert.That(TreeJson.StateText(TreeJson.WidgetNamed(tree, ModdedButton), "opens"), Is.EqualTo(ModdedScreen));
    }

    [Test]
    public void Click_TheModsOwnButtonByItsId_ShowsTheModsScreenInTheNextTree()
    {
        DrawAFrame();

        var refusal = _screen.View.Click(ModdedButton, atMilliseconds: 1);
        DrawAFrame();

        Assert.That(refusal, Is.EqualTo(InputRefusal.None));
        using var tree = TreeJson.Of(_screen.View.Tree);
        Assert.Multiple(() =>
        {
            Assert.That(_screen.View.Screen, Is.EqualTo(new NamespacedId(ModdedScreen)));
            Assert.That(
                TreeJson.Text(TreeJson.WidgetNamed(tree, "samplescreen.mod:notes-heading")),
                Is.EqualTo("The mod's own screen"));
            Assert.That(
                TreeJson.Text(TreeJson.WidgetNamed(tree, "samplescreen.mod:notes-line")),
                Is.EqualTo("Opened by a button this mod added to the sample screen"));
        });
    }

    [TestCase("samplescreen:heading", "Foreground", 240, 224, 160)]
    [TestCase("samplescreen:step", "Surface", 75, 107, 50)]
    [TestCase("samplescreen:entries", "Background", 26, 36, 26)]
    [TestCase("samplescreen:spread", "Grid", 217, 79, 43)]
    public void Open_TheModdedScreen_DrawsThatWidgetInTheColourTheModPatched(
        string widget, string field, byte red, byte green, byte blue)
    {
        ref readonly var style = ref _screen.View.Tree.StyleOf(_screen.View.Tree.WidgetOf(widget));

        Assert.That(FieldOf(style, field), Is.EqualTo(new Rgba(red, green, blue, 255)));
    }

    /// <summary>
    /// The mod puts a font file of its own where the base pack's font is, so the screen goes on asking for
    /// the one font by name and is laid out in the mod's. The text is wider in it, which is what makes the
    /// modded picture differ from the base one everywhere there are words.
    /// </summary>
    [Test]
    public void TheFontOf_AModdedLoad_IsReadFromTheModsPackAtTheBasePacksOwnPath()
    {
        var modded = TheFontsPackAndPath(modded: true);
        var plain = TheFontsPackAndPath(modded: false);

        Assert.Multiple(() =>
        {
            Assert.That(modded.Pack, Is.EqualTo(SampleScreenPacks.ModPackId));
            Assert.That(plain.Pack, Is.EqualTo(SampleScreenPacks.BasePackId));
            Assert.That(modded.Path, Is.EqualTo(plain.Path), "the same font file path, in a later pack");
        });
    }

    [Test]
    public void Open_TheModdedScreen_LaysItsHeadingOutWiderThanTheBasePacksFontDoes()
    {
        using var plain = new OpenedScreen(
            () => Assert.Fail("The screen ordered a step from a test that wired none."));
        DrawAFrameOf(plain);
        DrawAFrame();

        Assert.That(
            TheHeadingsWidthOf(_screen),
            Is.Not.EqualTo(TheHeadingsWidthOf(plain)),
            "the same words, laid out by another face, come out another width");
    }

    // Presses the header of the second tab, which is where the mod puts its own widgets, and lays the screen
    // out again: a tab nothing shows lays out no rows, so what is in it is read after it is chosen.
    private void ChooseTheSecondTab()
    {
        _screen.View.Tree.SortBy("samplescreen:sheets", column: 1, atMilliseconds: 1);
        _screen.View.Draw(Screen, Screen, TreeJson.ADrawList());
    }

    private static int TheHeadingsWidthOf(OpenedScreen screen) =>
        screen.View.Tree.StateOf<TextWidget>(screen.View.Tree.WidgetOf("samplescreen:heading")).LaidOut.Width;

    // Which pack the font the screen asks for was read from, and the path it was read at. A load of its own
    // rather than the fixture's, because the two loads are what this test compares.
    private static (string Pack, string Path) TheFontsPackAndPath(bool modded)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = SampleScreenRun.OpenPacks(modded, SampleScreenRun.BesideTheProgram);
        var fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleScreenRun.LargestFontBytes, log.CreateLogger("engine:text"));
        var file = fonts.Registered(SampleScreenRun.TheFontOf(packs, fonts)).File!.Value;
        return (file.Pack.Pack, file.Path);
    }

    private void DrawAFrame() => DrawAFrameOf(_screen);

    private static void DrawAFrameOf(OpenedScreen screen)
    {
        ScreenFrames.TakeTheNextTickOf(screen.World, screen.View);
        screen.View.Draw(Screen, Screen, TreeJson.ADrawList());
    }

    // The one field of a resolved style a test case is about, by the name the style reads it under.
    private static Rgba? FieldOf(in ResolvedStyle style, string field) => field switch
    {
        "Background" => style.Background,
        "Surface" => style.Surface,
        "Foreground" => style.Foreground,
        "Accent" => style.Accent,
        "Grid" => style.Grid,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "No style field of that name."),
    };
}
