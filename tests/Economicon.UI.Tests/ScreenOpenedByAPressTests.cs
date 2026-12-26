// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The screen a press opens, written in the layout and not in code: a button carries the <c>pack:name</c> of
/// another screen of the load, a host reads it off the pressed button and opens that screen. It is the one
/// piece a pack with no code of its own needs to add a screen and reach it (goal work/m5-sample-screen, T8),
/// so a screen no pack declares and a kind no press reaches are both faults of the pack.
/// </summary>
public class ScreenOpenedByAPressTests
{
    private const int PixelSize = 13;

    private const string Screens = "defs/screens.json";

    // Two screens, with a button on the first naming the second: what a pack writes to let a press move from
    // one screen to the other.
    private const string TwoScreensAndAButtonBetweenThem = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:screen", "id": "testpack.screens:other" },
          { "type": "engine:widget", "id": "testpack.screens:to-the-other",
            "screen": "testpack.screens:main", "kind": "engine:button",
            "text": "The other screen", "opens": "testpack.screens:other" },
          { "type": "engine:widget", "id": "testpack.screens:other-heading",
            "screen": "testpack.screens:other", "kind": "engine:text", "text": "The other screen" }
        ]
        """;

    [Test]
    public void Open_AButtonNamingAScreenOfTheLoad_SaysWhichScreenAPressOnItOpens()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var tree = new WidgetTree();

        var load = ScreenPacks.Written(screens, folder, TwoScreensAndAButtonBetweenThem);
        screens.Open(tree, new NamespacedId("testpack.screens:main"), new FixedAdvanceFontFace(), PixelSize);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.That(
            tree.StateOf<ButtonWidget>(tree.ChildOf(WidgetTree.Root, 0)).Opens,
            Is.EqualTo(new NamespacedId("testpack.screens:other")));
    }

    /// <summary>
    /// What the piece exists for: the screen the press named is opened in the same tree, holding the widgets
    /// that screen declares and none of the first screen's.
    /// </summary>
    [Test]
    public void Open_TheScreenThePressedButtonNames_HoldsTheWidgetsThatScreenDeclares()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var tree = new WidgetTree();
        var load = ScreenPacks.Written(screens, folder, TwoScreensAndAButtonBetweenThem);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        screens.Open(tree, new NamespacedId("testpack.screens:main"), new FixedAdvanceFontFace(), PixelSize);
        var asked = tree.StateOf<ButtonWidget>(tree.ChildOf(WidgetTree.Root, 0)).Opens!.Value;

        screens.Open(tree, asked, new FixedAdvanceFontFace(), PixelSize);

        Assert.Multiple(() =>
        {
            Assert.That(tree.Screen, Is.EqualTo(new NamespacedId("testpack.screens:other")));
            Assert.That(tree.IdOf(tree.ChildOf(WidgetTree.Root, 0)), Is.EqualTo("testpack.screens:other-heading"));
            Assert.That(tree.ChildCountOf(WidgetTree.Root), Is.EqualTo(1));
        });
    }

    [Test]
    public void Load_AButtonNamingAScreenNoPackDeclares_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string AScreenThatIsNotThere = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:to-the-other",
                "screen": "testpack.screens:main", "kind": "engine:button",
                "text": "The other screen", "opens": "testpack.screens:gone" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AScreenThatIsNotThere);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.ScreenNotDeclared));
            Assert.That(load.Errors[0].Message, Does.Contain("testpack.screens:gone"));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo(ScreenPacks.Pack));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(Screens));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(5));
        });
    }

    [Test]
    public void Load_AKindNoPressReachesNamingAScreen_SaysThatKindOpensNone()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string ALabelThatOpensAScreen = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:screen", "id": "testpack.screens:other" },
              { "type": "engine:widget", "id": "testpack.screens:heading",
                "screen": "testpack.screens:main", "kind": "engine:text",
                "text": "A heading", "opens": "testpack.screens:other" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ALabelThatOpensAScreen);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
            Assert.That(load.Errors[0].Message, Does.Contain("engine:text").And.Contain("opens"));
            Assert.That(
                load.Errors[0].Where.Line,
                Is.EqualTo(6),
                "the line the 'opens' is written on, not the line the def starts on");
        });
    }

    /// <summary>
    /// An agent reads a screen as a tree and has no other way to see where a press would take it, so the
    /// screen a button opens is part of what the button reports (<c>.claude/rules/visibility.md</c>).
    /// </summary>
    [Test]
    public void Take_AButtonThatOpensAScreen_ReportsTheScreenItOpens()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var tree = new WidgetTree();
        var load = ScreenPacks.Written(screens, folder, TwoScreensAndAButtonBetweenThem);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        screens.Open(tree, new NamespacedId("testpack.screens:main"), new FixedAdvanceFontFace(), PixelSize);
        tree.LayOut(640, 480);
        var copy = new ScreenCopy();

        copy.Take(tree, frame: 1);

        Assert.That(
            Fields.Of(copy, tree.ChildOf(WidgetTree.Root, 0)),
            Does.Contain("opens=testpack.screens:other"));
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => $"{fault.Where}: {ContentError.NameOf(fault.Kind)}"));
}
