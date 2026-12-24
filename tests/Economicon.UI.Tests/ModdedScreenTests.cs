// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The moddability proof for screens (goal work/m5-layout-files, <i>Done when</i>: "Mods change screens"): a
/// data-only pack committed under <c>testmods/packs</c>, carrying no code and named by no file the engine
/// ships, moves a widget to another container, patches a property, removes a widget and adds a whole screen
/// over the game's own view model - each read back off the widget tree the load builds. Two mods patching one
/// screen apply in load order, a clash between two packs' operations is reported the way the loader reports
/// one for any def, and a screen a mod broke leaves the screens already in use in use.
/// </summary>
public class ModdedScreenTests
{
    private const int PixelSize = 13;

    private WidgetTree _tree = null!;

    private FixedAdvanceFontFace _face = null!;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _face = new FixedAdvanceFontFace();
    }

    /// <summary>
    /// The risk the shape was fixed against (goal.md, <i>Risks</i>): the loader's operations were made for
    /// defs with fields, so a widget nested several levels down must be reachable by its ID alone. The mod
    /// writes no path through the containers above the widget, only the one field that says who holds it.
    /// </summary>
    [Test]
    public void Load_AModMovingAWidgetFourLevelsDownByItsIdAlone_HoldsItUnderTheContainerItNames()
    {
        var screens = LayoutPacks.Library();
        var load = LayoutPacks.Load(screens, LayoutPacks.Game, LayoutPacks.Mod);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var view = new WarmthView { Place = "Rimehold" };

        screens.Open(_tree, new NamespacedId(LayoutPacks.Screen), _face, PixelSize, LayoutPacks.Bound(view));

        var body = _tree.ChildOf(WidgetTree.Root, 0);
        Assert.Multiple(() =>
        {
            var moved = _tree.ChildOf(body, _tree.ChildCountOf(body) - 1);
            Assert.That(
                _tree.StateOf<TextWidget>(moved).Text,
                Is.EqualTo("Rimehold"),
                "the moved widget is a child of the body now, still bound to what it was bound to");
            var left = _tree.ChildOf(_tree.ChildOf(body, 1), 0);
            Assert.That(
                _tree.ChildCountOf(left), Is.Zero, "and no longer under the container the game wrote it in");
        });
    }

    [Test]
    public void Load_AModPatchingOneWidgetsText_ChangesThatTextAndLeavesTheWidgetsBesideItAlone()
    {
        var screens = LayoutPacks.Library();
        var load = LayoutPacks.Load(screens, LayoutPacks.Game, LayoutPacks.Mod);
        Assert.That(load.Errors, Is.Empty, Faults(load));

        screens.Open(
            _tree, new NamespacedId(LayoutPacks.Screen), _face, PixelSize, LayoutPacks.Bound(new WarmthView()));

        var body = _tree.ChildOf(WidgetTree.Root, 0);
        Assert.Multiple(() =>
        {
            Assert.That(
                _tree.StateOf<TextWidget>(_tree.ChildOf(body, 0)).Text, Is.EqualTo(LayoutPacks.TheModsHeading));
            Assert.That(
                _tree.StateOf<TextWidget>(_tree.ChildOf(body, 0)).PixelSize,
                Is.EqualTo(PixelSize),
                "a patch writes the field it names and leaves the rest of the widget as the game wrote it");
        });
    }

    [Test]
    public void Load_AModRemovingAWidget_BuildsTheScreenWithoutIt()
    {
        var screens = LayoutPacks.Library();
        var withoutTheMod = LayoutPacks.Library();
        Assert.That(LayoutPacks.Load(withoutTheMod, LayoutPacks.Game).Errors, Is.Empty);
        var load = LayoutPacks.Load(screens, LayoutPacks.Game, LayoutPacks.Mod);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var asTheGameWroteIt = new WidgetTree();
        withoutTheMod.Open(
            asTheGameWroteIt,
            new NamespacedId(LayoutPacks.Screen),
            _face,
            PixelSize,
            LayoutPacks.Bound(new WarmthView()));

        screens.Open(
            _tree, new NamespacedId(LayoutPacks.Screen), _face, PixelSize, LayoutPacks.Bound(new WarmthView()));

        Assert.That(
            _tree.Count,
            Is.EqualTo(asTheGameWroteIt.Count - 1),
            "the screen holds one widget fewer than the game's own pack wrote");
        Assert.That(
            TextsOf(_tree),
            Has.None.EqualTo(LayoutPacks.TheRemovedWidgetsText),
            "and the widget the mod removed is not among them");
    }

    [Test]
    public void Load_AModAddingAScreenOverTheGamesViewModel_PublishesItAndBindsItsWidgets()
    {
        var screens = LayoutPacks.Library();
        var load = LayoutPacks.Load(screens, LayoutPacks.Game, LayoutPacks.Mod);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var view = new WarmthView { Place = "Stonewater" };

        screens.Open(_tree, new NamespacedId(LayoutPacks.AddedScreen), _face, PixelSize, LayoutPacks.Bound(view));

        Assert.Multiple(() =>
        {
            Assert.That(
                screens.Screens.Select(screen => screen.Id.ToString()),
                Does.Contain(LayoutPacks.AddedScreen),
                "a screen no pack of the game declares is published under the mod's own ID");
            var added = _tree.ChildOf(_tree.ChildOf(WidgetTree.Root, 0), 0);
            Assert.That(
                _tree.StateOf<TextWidget>(added).Text,
                Is.EqualTo("Stonewater"),
                "and its widgets are bound to the view model the game already had");
        });
    }

    [Test]
    public void Load_TwoModsPatchingOneWidget_LeavesTheOneThatLoadsLaterShowing()
    {
        var screens = LayoutPacks.Library();

        var load = LayoutPacks.Load(screens, LayoutPacks.Game, LayoutPacks.Mod, LayoutPacks.LaterMod);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        screens.Open(
            _tree, new NamespacedId(LayoutPacks.Screen), _face, PixelSize, LayoutPacks.Bound(new WarmthView()));
        var heading = _tree.ChildOf(_tree.ChildOf(WidgetTree.Root, 0), 0);
        Assert.That(
            _tree.StateOf<TextWidget>(heading).Text,
            Is.EqualTo(LayoutPacks.TheLaterModsHeading),
            "the pack that loads later writes over the one before it, as it does for any def");
    }

    /// <summary>
    /// A clash between two packs is the loader's own, not the screen stage's: one pack removed the widget and
    /// the next patches it, so the fault is reported at the patching pack's line with the removing pack's
    /// beside it, under the kind and the IDs the loader reports for a def of any type.
    /// </summary>
    [Test]
    public void Load_TwoPacksWhoseOperationsClashOnOneScreen_ReportsItTheWayTheLoaderReportsItForAnyDef()
    {
        var screens = LayoutPacks.Library();

        var load = LayoutPacks.Load(screens, LayoutPacks.Game, LayoutPacks.Mod, LayoutPacks.ClashingMod);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        var fault = load.Errors[0];
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.OperationOnMissingDef));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Resolving));
            Assert.That(fault.Where.Pack, Is.EqualTo(LayoutPacks.ClashingMod));
            Assert.That(fault.Where.Path, Is.EqualTo(LayoutPacks.Defs));
            Assert.That(fault.Where.Line, Is.GreaterThan(0));
            Assert.That(
                fault.Also?.Pack,
                Is.EqualTo(LayoutPacks.Mod),
                "the pack that took the widget away is named beside the one that tried to patch it");
            Assert.That(
                fault.Ids,
                Is.EqualTo(new[]
                {
                    ScreenLibrary.WidgetDefType.ToString(), LayoutPacks.Footer, "patch",
                }),
                "the def type, the ID and the operation, as a tool reads them for any def");
        });
    }

    [Test]
    public void Load_AModThatBrokeAScreen_ReportsItsPackFileAndLineAndLeavesTheScreensAlreadyInUseInUse()
    {
        var screens = LayoutPacks.Library();
        Assert.That(LayoutPacks.Load(screens, LayoutPacks.Game, LayoutPacks.Mod).Errors, Is.Empty);
        var published = screens.Screens.Select(screen => screen.Id).ToArray();

        var load = LayoutPacks.Load(screens, LayoutPacks.Game, LayoutPacks.BrokenMod);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.WidgetNotOnTheScreen));
            Assert.That(
                load.Errors[0].Where.Pack,
                Is.EqualTo(LayoutPacks.BrokenMod),
                "the pack that wrote the value, not the pack that wrote the widget");
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(LayoutPacks.Defs));
            Assert.That(load.Errors[0].Where.Line, Is.GreaterThan(0));
            Assert.That(
                screens.Screens.Select(screen => screen.Id),
                Is.EqualTo(published),
                "a load that reported anything publishes nothing, so no half-built screen replaces them");
        });
    }

    // Every run of text the tree holds, which is how a removed widget is told from a moved one.
    private static string[] TextsOf(WidgetTree tree) =>
        [.. Enumerable
            .Range(0, tree.Count)
            .Where(at => tree.IdOfKind(tree.KindOf(at)).Equals(WidgetTree.Text))
            .Select(at => tree.StateOf<TextWidget>(at).Text)];

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => $"{fault.Where}: {fault.Message}"));
}
