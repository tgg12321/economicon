// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Screens as pack content (design section 10, goal work/m5-layout-files): one def per screen and one per
/// widget, each widget naming the screen it is on and the widget that holds it, loaded through the def
/// registry and checked by the library's own stage. A screen built from a pack is the same widget tree the
/// equivalent code builds, and a mod reaches a widget nested any number of levels down by its ID.
/// </summary>
public class ScreenLoadTests
{
    private const int PixelSize = 13;

    private const string Screen = "testpack.screens:main";

    // One container holding one text widget: the smallest screen that has a parent, a child and a run of text.
    private const string AColumnAndAText = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:body",
            "screen": "testpack.screens:main", "kind": "engine:column" },
          { "type": "engine:widget", "id": "testpack.screens:greeting",
            "screen": "testpack.screens:main", "kind": "engine:text",
            "holder": "testpack.screens:body", "text": "Trade" }
        ]
        """;

    // Four widgets in a chain, so the deepest is three levels under the screen's root.
    private const string AChainOfFour = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:body",
            "screen": "testpack.screens:main", "kind": "engine:column" },
          { "type": "engine:widget", "id": "testpack.screens:row",
            "screen": "testpack.screens:main", "kind": "engine:row",
            "holder": "testpack.screens:body" },
          { "type": "engine:widget", "id": "testpack.screens:inner",
            "screen": "testpack.screens:main", "kind": "engine:column",
            "holder": "testpack.screens:row" },
          { "type": "engine:widget", "id": "testpack.screens:deep",
            "screen": "testpack.screens:main", "kind": "engine:text",
            "holder": "testpack.screens:inner", "text": "Deep" }
        ]
        """;

    [Test]
    public void Build_APackOfAColumnAndAText_IsTheTreeTheEquivalentCodeBuilds()
    {
        using var folder = TestFolder.Create();
        var face = new FixedAdvanceFontFace();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var load = ScreenPacks.Written(screens, folder, AColumnAndAText);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();

        screens.Build(tree, new NamespacedId(Screen), face, PixelSize);

        var written = Coded(face);
        Assert.Multiple(() =>
        {
            Assert.That(tree.Count, Is.EqualTo(written.Count));
            Assert.That(tree.ChildCountOf(WidgetTree.Root), Is.EqualTo(1));
            Assert.That(tree.IdOfKind(tree.KindOf(tree.ChildOf(WidgetTree.Root, 0))),
                Is.EqualTo(WidgetTree.Column));
            var body = tree.ChildOf(WidgetTree.Root, 0);
            Assert.That(tree.ChildCountOf(body), Is.EqualTo(1));
            var greeting = tree.ChildOf(body, 0);
            Assert.That(tree.IdOfKind(tree.KindOf(greeting)), Is.EqualTo(WidgetTree.Text));
            Assert.That(tree.StateOf<TextWidget>(greeting).Text, Is.EqualTo("Trade"));
            Assert.That(tree.StateOf<TextWidget>(greeting).PixelSize, Is.EqualTo(PixelSize));
        });
    }

    /// <summary>
    /// The experiment the shape was fixed on (goal.md, <i>Risks</i>): M3's operations were made for defs with
    /// fields, so a widget nested several levels down has to be reachable by its own ID. One def per widget
    /// makes depth a field, and a mod moves the deepest of four by patching that one field.
    /// </summary>
    [Test]
    public void Load_AModPatchingTheHolderOfAWidgetThreeLevelsDown_MovesItInTheTreeItBuilds()
    {
        using var folder = TestFolder.Create();
        var face = new FixedAdvanceFontFace();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string MovesTheDeepestToTheTop = """
            [
              { "type": "engine:widget", "id": "testpack.screens:deep",
                "patch": { "holder": "testpack.screens:body" } }
            ]
            """;

        var load = ScreenPacks.Written(
            screens, folder, (ScreenPacks.Pack, AChainOfFour), (ScreenPacks.Mod, MovesTheDeepestToTheTop));

        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Build(tree, new NamespacedId(Screen), face, PixelSize);
        var body = tree.ChildOf(WidgetTree.Root, 0);
        Assert.Multiple(() =>
        {
            Assert.That(tree.ChildCountOf(body), Is.EqualTo(2), "the moved widget is a child of the body now");
            var moved = tree.ChildOf(body, 1);
            Assert.That(tree.StateOf<TextWidget>(moved).Text, Is.EqualTo("Deep"));
            var inner = tree.ChildOf(tree.ChildOf(body, 0), 0);
            Assert.That(tree.ChildCountOf(inner), Is.Zero, "and no longer a child of where it was written");
        });
    }

    [Test]
    public void Load_AWidgetOfAKindNothingRegistered_ReportsThePackTheFileAndTheLineOfTheKind()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string AKindNothingRegistered = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": "testpack.screens:nothing" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AKindNothingRegistered);

        Assert.That(load.Errors.Length, Is.EqualTo(1), Faults(load));
        var fault = load.Errors[0];
        Assert.Multiple(() =>
        {
            Assert.That(fault.Message, Does.Contain("testpack.screens:nothing"));
            Assert.That(fault.Where.Pack, Is.EqualTo(ScreenPacks.Pack));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/screens.json"));
            Assert.That(fault.Where.Line, Is.EqualTo(4));
        });
    }

    [Test]
    public void Load_AWidgetHeldByOneOnAnotherScreen_ReportsTheHolder()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string AHolderOnAnotherScreen = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:screen", "id": "testpack.screens:other" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": "engine:column" },
              { "type": "engine:widget", "id": "testpack.screens:stray",
                "screen": "testpack.screens:other", "kind": "engine:column",
                "holder": "testpack.screens:body" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AHolderOnAnotherScreen);

        Assert.That(load.Errors.Length, Is.EqualTo(1), Faults(load));
        Assert.That(load.Errors[0].Message, Does.Contain("testpack.screens:body"));
    }

    [Test]
    public void Load_WidgetsHoldingEachOtherInACircle_ReportsTheCircle()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string ACircle = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:first",
                "screen": "testpack.screens:main", "kind": "engine:column",
                "holder": "testpack.screens:second" },
              { "type": "engine:widget", "id": "testpack.screens:second",
                "screen": "testpack.screens:main", "kind": "engine:column",
                "holder": "testpack.screens:first" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ACircle);

        Assert.That(
            load.Errors,
            Has.Length.EqualTo(1),
            "one circle reads as one fault, not as one per widget of it");
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.WidgetsHoldEachOther));
            Assert.That(load.Errors[0].Message, Does.Contain("circle"));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(5), "the line the holder was written on");
        });
    }

    /// <summary>
    /// A container that holds itself is the smallest circle there is, and is refused as one: nothing under
    /// it would ever be reached from the screen's root (goal.md of work/m5-layout-files, <i>Risks</i>).
    /// </summary>
    [Test]
    public void Load_AContainerHeldByItself_ReportsTheCircleWithTheLineOfTheHolder()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string AContainerHoldingItself = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": "engine:column",
                "holder": "testpack.screens:body" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AContainerHoldingItself);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.WidgetsHoldEachOther));
            Assert.That(load.Errors[0].Message, Does.Contain("testpack.screens:body"));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(5), "the line the holder was written on");
        });
    }

    [Test]
    public void Load_AWidgetNestedDeeperThanAScreenNeeds_ReportsHowDeepItMayBe()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());

        var load = ScreenPacks.Written(screens, folder, AChainOf(ScreenLibrary.MostNesting + 2));

        Assert.That(load.Errors, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.WidgetNestedTooDeep));
            Assert.That(
                load.Errors[0].Message, Does.Contain($"more than {ScreenLibrary.MostNesting} widgets deep"));
            Assert.That(
                load.Errors[0].Where.Path,
                Is.EqualTo("defs/screens.json"),
                "at the file and line the holder that nested it that deep was passed on");
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(1));
        });
    }

    [Test]
    public void Load_AWidgetNestedAsDeepAsAScreenMayBe_ReportsNothing()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());

        var load = ScreenPacks.Written(screens, folder, AChainOf(ScreenLibrary.MostNesting + 1));

        Assert.That(load.Errors, Is.Empty, Faults(load));
    }

    // A screen whose widgets are one chain: the first is held by the screen's root, so a chain of n widgets
    // has its last one n - 1 widgets deep.
    private static string AChainOf(int widgets) =>
        "[ { \"type\": \"engine:screen\", \"id\": \"testpack.screens:main\" }, "
        + string.Join(", ", Enumerable.Range(0, widgets).Select(OneOfTheChain))
        + " ]";

    private static string OneOfTheChain(int at) =>
        $"{{ \"type\": \"engine:widget\", \"id\": \"testpack.screens:w{at}\", "
        + "\"screen\": \"testpack.screens:main\", \"kind\": \"engine:column\""
        + (at == 0 ? string.Empty : $", \"holder\": \"testpack.screens:w{at - 1}\"")
        + " }";

    [Test]
    public void Load_ATextWidgetWithNoText_ReportsTheWidget()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string ATextWithNoText = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:greeting",
                "screen": "testpack.screens:main", "kind": "engine:text" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ATextWithNoText);

        Assert.That(load.Errors.Length, Is.EqualTo(1), Faults(load));
        Assert.That(load.Errors[0].Message, Does.Contain("text"));
    }

    [Test]
    public void Load_AScreenAndItsWidgets_ListsTheScreenWithWhereItCameFrom()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());

        var load = ScreenPacks.Written(screens, folder, AColumnAndAText);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.That(screens.Screens.Length, Is.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(screens.Screens[0].Id, Is.EqualTo(new NamespacedId(Screen)));
            Assert.That(screens.Screens[0].Where.Pack, Is.EqualTo(ScreenPacks.Pack));
            Assert.That(screens.Screens[0].Where.Path, Is.EqualTo("defs/screens.json"));
        });
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.Message));

    // The same screen written by hand, which the pack's tree must come out equal to.
    private static WidgetTree Coded(IFontFace face)
    {
        var tree = new WidgetTree();
        var body = tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Column), default);
        tree.Add(body, tree.KindFor(WidgetTree.Text), default, new TextWidget("Trade", face, PixelSize));
        return tree;
    }
}
