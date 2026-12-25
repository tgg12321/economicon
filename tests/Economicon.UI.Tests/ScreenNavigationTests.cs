// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Moving between the screens of a pack from the screens themselves: a widget's file names the screen a
/// press on it opens (<see cref="WidgetDef.Opens"/>), the tree answers which screen that is without whoever
/// shows the screens knowing what kind of widget it was, and a screen named that no pack declares is a fault
/// of the pack rather than a button that does nothing.
/// </summary>
/// <remarks>
/// Opening the screen is the caller's own step and never the tree's: building a screen reads the loaded defs
/// and allocates, which is work that belongs off the thread that draws (design section 4.2), so the tree says
/// what was asked for and whoever owns the screens does it between frames.
/// </remarks>
public class ScreenNavigationTests
{
    private const int PixelSize = 13;

    private const string Main = "testpack.screens:main";

    private const string Settings = "testpack.screens:settings";

    // Two screens, each with a button that opens the other, which is the smallest pack a player can move
    // round without a command line.
    private const string TwoScreensThatOpenEachOther = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:to-settings",
            "screen": "testpack.screens:main", "kind": "engine:button", "text": "Settings",
            "opens": "testpack.screens:settings", "height": { "pixels": 24 } },
          { "type": "engine:screen", "id": "testpack.screens:settings" },
          { "type": "engine:widget", "id": "testpack.screens:to-main",
            "screen": "testpack.screens:settings", "kind": "engine:button", "text": "Back",
            "opens": "testpack.screens:main", "height": { "pixels": 24 } },
          { "type": "engine:widget", "id": "testpack.screens:knob",
            "screen": "testpack.screens:settings", "kind": "engine:text", "text": "Volume" }
        ]
        """;

    private TestFolder _folder = null!;
    private ScreenLibrary _screens = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = TestFolder.Create();
        _screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        _tree = new WidgetTree();
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    /// <summary>
    /// The button's own file says where it goes, so whoever shows the screens reads the screen to open off
    /// the widget a press landed on and needs no list of its own.
    /// </summary>
    [Test]
    public void Open_AScreenWhoseButtonOpensAnother_SaysWhichScreenThatButtonOpens()
    {
        LoadTheTwoScreens();
        _screens.Open(_tree, new NamespacedId(Main), new FixedAdvanceFontFace(), PixelSize);

        var opens = _tree.ScreenOpenedBy(_tree.WidgetOf("testpack.screens:to-settings"));

        Assert.That(opens, Is.EqualTo(new NamespacedId(Settings)));
    }

    /// <summary>
    /// A widget of a kind that cannot name a screen opens none, and so does the root nothing was written
    /// for: the answer is the same for both, so nothing reading it has to ask what kind a widget is.
    /// </summary>
    [Test]
    public void Open_AWidgetOfAKindThatNamesNoScreen_OpensNone()
    {
        LoadTheTwoScreens();
        _screens.Open(_tree, new NamespacedId(Settings), new FixedAdvanceFontFace(), PixelSize);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.ScreenOpenedBy(_tree.WidgetOf("testpack.screens:knob")), Is.Null);
            Assert.That(_tree.ScreenOpenedBy(WidgetTree.Root), Is.Null);
        });
    }

    /// <summary>
    /// A press by widget ID is how an agent moves between screens, and it leaves the screen to open on the
    /// widget it landed on: the press itself opens nothing, because building a screen is work for the thread
    /// that owns the screens and not for the one that drew the press.
    /// </summary>
    [Test]
    public void Click_OnAButtonThatOpensAScreen_LandsOnItAndLeavesTheScreenToOpenOnIt()
    {
        LoadTheTwoScreens();
        _screens.Open(_tree, new NamespacedId(Main), new FixedAdvanceFontFace(), PixelSize);
        _tree.LayOut(200, 100);

        var refusal = _tree.Click("testpack.screens:to-settings", atMilliseconds: 1);

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
            Assert.That(_tree.Screen, Is.EqualTo(new NamespacedId(Main)), "the tree opened a screen itself");
            Assert.That(
                _tree.ScreenOpenedBy(_tree.WidgetOf("testpack.screens:to-settings")),
                Is.EqualTo(new NamespacedId(Settings)));
        });
    }

    /// <summary>
    /// The keyboard moves between screens the same way: the focus reaches the button, the activation answers
    /// which widget took it, and the screen it opens is read off that widget. Nothing of this path is the
    /// pointer's own.
    /// </summary>
    [Test]
    public void Navigate_ActivatingAFocusedButtonThatOpensAScreen_AnswersTheWidgetItsScreenIsReadFrom()
    {
        LoadTheTwoScreens();
        _screens.Open(_tree, new NamespacedId(Main), new FixedAdvanceFontFace(), PixelSize);
        _tree.LayOut(200, 100);
        _tree.Navigate(NavigationAction.FocusTheNext);

        var activated = _tree.Navigate(NavigationAction.Activate);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.IdOf(activated), Is.EqualTo("testpack.screens:to-settings"));
            Assert.That(_tree.ScreenOpenedBy(activated), Is.EqualTo(new NamespacedId(Settings)));
        });
    }

    /// <summary>
    /// An agent reads which screen each widget opens out of the tree, so a screen's whole navigation can be
    /// checked without a window (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Take_AScreenWhoseButtonOpensAnother_WritesTheScreenItOpensIntoTheWidgetsState()
    {
        LoadTheTwoScreens();
        _screens.Open(_tree, new NamespacedId(Main), new FixedAdvanceFontFace(), PixelSize);
        _tree.LayOut(200, 100);
        var copy = new ScreenCopy();

        copy.Take(_tree, frame: 1);

        var button = _tree.WidgetOf("testpack.screens:to-settings");
        Assert.That(Fields.Of(copy, button), Does.Contain($"opens={Settings}"));
    }

    /// <summary>
    /// A screen no pack of the load declares is the fault a typo in a navigation button really is, reported
    /// at the line the name is on with the pack and the file, so a modder fixes it from the one run.
    /// </summary>
    [Test]
    public void Load_AButtonOpeningAScreenNoPackDeclares_ReportsThePackTheFileAndTheLine()
    {
        const string OpensNowhere = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:astray",
                "screen": "testpack.screens:main", "kind": "engine:button", "text": "Away",
                "opens": "testpack.screens:gone", "height": { "pixels": 24 } }
            ]
            """;

        var load = ScreenPacks.Written(_screens, _folder, OpensNowhere);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.ScreenNotDeclared));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo(ScreenPacks.Pack));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo("defs/screens.json"));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(5));
            Assert.That(load.Errors[0].Message, Does.Contain("testpack.screens:gone"));
        });
    }

    /// <summary>
    /// A kind nothing can be pressed on opens no screen, so a file that named one on it is told that rather
    /// than leaving a label a player will never get anywhere with.
    /// </summary>
    [Test]
    public void Load_AnOpensOnAKindNothingIsPressedOn_ReportsTheKindHasNoSuchField()
    {
        const string OpensOnALabel = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:screen", "id": "testpack.screens:settings" },
              { "type": "engine:widget", "id": "testpack.screens:label",
                "screen": "testpack.screens:main", "kind": "engine:text", "text": "Away",
                "opens": "testpack.screens:settings" }
            ]
            """;

        var load = ScreenPacks.Written(_screens, _folder, OpensOnALabel);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(6));
            Assert.That(load.Errors[0].Message, Does.Contain("engine:text"));
        });
    }

    private void LoadTheTwoScreens()
    {
        var load = ScreenPacks.Written(_screens, _folder, TwoScreensThatOpenEachOther);
        Assert.That(load.Errors, Is.Empty, Faults(load));
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.Message));
}
