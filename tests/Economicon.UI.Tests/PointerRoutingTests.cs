// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Where the pointer goes on a screen of two buttons, one above the other, driven by injected pointer frames
/// alone with no window and no host: who is hovered, who is pressed, which release is a click and which is
/// not, and what a press holds on to while the pointer wanders off it and back.
/// </summary>
[TestFixture]
internal sealed class PointerRoutingTests
{
    private const int Screen = 40;
    private const int Half = Screen / 2;

    // The buttons take the left half of the screen, so there is somewhere on it the pointer touches no
    // widget that answers it: a press beside the buttons is a press on the game behind them.
    private static readonly (int X, int Y) InTheTop = (10, 10);
    private static readonly (int X, int Y) InTheBottom = (10, 30);
    private static readonly (int X, int Y) Beside = (30, 10);

    private static readonly WidgetLayout Box = new() { Width = Half, Height = Half };

    private WidgetTree _tree = null!;
    private ButtonWidget _top = null!;
    private int _topButton;
    private int _bottomButton;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        var button = _tree.KindFor(WidgetTree.Button);
        _top = new ButtonWidget("buy", new FixedAdvanceFontFace(), 2);
        _topButton = _tree.Add(WidgetTree.Root, button, Box, _top);
        _bottomButton = _tree.Add(
            WidgetTree.Root, button, Box, new ButtonWidget("sell", new FixedAdvanceFontFace(), 2));
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void ReportPointer_ThePointerOverAButton_HoversThatButtonAlone()
    {
        Move(InTheTop);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.IsHovered(_topButton), Is.True);
            Assert.That(_tree.IsHovered(_bottomButton), Is.False);
        });
    }

    [Test]
    public void ReportPointer_ThePointerMovedOffAButton_LeavesItHoveredNoLonger()
    {
        Move(InTheTop);

        Move(InTheBottom);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.IsHovered(_topButton), Is.False);
            Assert.That(_tree.IsHovered(_bottomButton), Is.True);
        });
    }

    [Test]
    public void ReportPointer_AButtonUnderTheButtonGoingDown_IsPressedAndNotYetClicked()
    {
        Move(InTheTop);

        var clicked = Press(InTheTop);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.IsPressed(_topButton), Is.True);
            Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget), "a press alone is not a click");
        });
    }

    [Test]
    public void ReportPointer_AButtonReleasedWhereItWasPressed_IsOneClickAndNoLongerPressed()
    {
        Press(InTheTop);

        var clicked = Release(InTheTop);

        Assert.Multiple(() =>
        {
            Assert.That(clicked, Is.EqualTo(_topButton));
            Assert.That(_tree.IsPressed(_topButton), Is.False);
            Assert.That(_tree.IsHovered(_topButton), Is.True, "the pointer is still over it");
        });
    }

    [Test]
    public void ReportPointer_AButtonReleasedAwayFromWhereItWasPressed_IsNoClick()
    {
        Press(InTheTop);

        var clicked = Release(Beside);

        Assert.Multiple(() =>
        {
            Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_tree.IsPressed(_topButton), Is.False);
        });
    }

    [Test]
    public void ReportPointer_APressAndAReleaseInOneFrame_IsOneClickThatStillShowsThePress()
    {
        var clicked = _tree.ReportPointer(
            new PointerFrame(InTheTop.X, InTheTop.Y) { WentDown = true, WentUp = true }, WidgetLooks.Neutral);

        Assert.Multiple(() =>
        {
            Assert.That(clicked, Is.EqualTo(_topButton));
            Assert.That(
                _tree.IsPressed(_topButton),
                Is.True,
                "the frame drawn after this one is the only chance to show the press");
        });
    }

    [Test]
    public void ReportPointer_TheFrameAfterAPressAndAReleaseInOneFrame_ShowsThePressNoLonger()
    {
        _tree.ReportPointer(
            new PointerFrame(InTheTop.X, InTheTop.Y) { WentDown = true, WentUp = true }, WidgetLooks.Neutral);

        Move(InTheTop);

        Assert.That(_tree.IsPressed(_topButton), Is.False);
    }

    /// <summary>
    /// The platform hands a whole frame's button changes at once, so one frame can carry a press, its
    /// release and the press that follows them. The click of the first press is this frame's, and the second
    /// press is the button's to hold, so the release that comes later is a click of its own.
    /// </summary>
    [Test]
    public void ReportPointer_AWholeClickInAFrameTheButtonIsStillDownAfter_ClicksAgainOnTheNextRelease()
    {
        Move(InTheTop);
        var first = ClickAndPressAgain(InTheTop);

        var second = Release(InTheTop);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(_topButton), "the click the frame carried whole");
            Assert.That(second, Is.EqualTo(_topButton), "the press the same frame began is the button's too");
        });
    }

    [Test]
    public void ReportPointer_AFrameReleasingAHeldPressAndMakingAnother_LeavesTheButtonPressedAndClicksBoth()
    {
        Press(InTheTop);

        var first = ClickAndPressAgain(InTheTop);
        var pressedAfter = _tree.IsPressed(_topButton);
        var second = Release(InTheTop);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(_topButton), "the release of the press the frame began with");
            Assert.That(pressedAfter, Is.True, "the press made in the same frame is still down");
            Assert.That(second, Is.EqualTo(_topButton), "and its own release is a click of its own");
        });
    }

    /// <summary>
    /// The press made in the frame that released an earlier one keeps the pointer like any other: dragged
    /// off every widget while still down, the screen still owns it, so the game behind never sees it.
    /// </summary>
    [Test]
    public void PointerIsTaken_APressMadeInTheFrameThatReleasedAnotherAndDraggedOff_StaysTrue()
    {
        Press(InTheTop);
        ClickAndPressAgain(InTheTop);

        Move(Beside, held: true);

        Assert.That(_tree.PointerIsTaken, Is.True);
    }

    [Test]
    public void ReportPointer_ThePointerDraggedOffAPressedButton_ShowsThePressNoLongerButKeepsIt()
    {
        Press(InTheTop);

        Move(InTheBottom, held: true);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.IsPressed(_topButton), Is.False, "the press shows only while the pointer is over it");
            Assert.That(_tree.IsHovered(_bottomButton), Is.False, "the press holds the pointer, so nothing else hovers");
            Assert.That(_tree.IsPressed(_bottomButton), Is.False);
        });
    }

    [Test]
    public void ReportPointer_ThePointerDraggedOffAPressedButtonAndBack_ShowsThePressAgainAndClicks()
    {
        Press(InTheTop);
        Move(InTheBottom, held: true);

        Move(InTheTop, held: true);
        var pressedOnTheWayBack = _tree.IsPressed(_topButton);
        var clicked = Release(InTheTop);

        Assert.Multiple(() =>
        {
            Assert.That(pressedOnTheWayBack, Is.True);
            Assert.That(clicked, Is.EqualTo(_topButton));
        });
    }

    [Test]
    public void ReportPointer_APressDraggedOntoAnotherButtonAndReleasedThere_ClicksNeither()
    {
        Press(InTheTop);
        Move(InTheBottom, held: true);

        var clicked = Release(InTheBottom);

        Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget));
    }

    [Test]
    public void ReportPointer_AReleaseOverAButtonThePressBeganBeside_IsNoClick()
    {
        Press(Beside);

        var clicked = Release(InTheTop);

        Assert.Multiple(() =>
        {
            Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget), "the press began on the game, so the game keeps it");
            Assert.That(_tree.IsPressed(_topButton), Is.False);
        });
    }

    [Test]
    public void ReportPointer_AFrameTheButtonIsNoLongerDownIn_EndsThePressWithNoClick()
    {
        Press(InTheTop);

        var clicked = Move(InTheTop);

        Assert.Multiple(() =>
        {
            Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget), "no release was reported, so nothing was clicked");
            Assert.That(_tree.IsPressed(_topButton), Is.False);
        });
    }

    [Test]
    public void ReportPointer_ThePointerOverADisabledButton_HoversNothing()
    {
        _top.Enabled = false;

        Move(InTheTop);

        Assert.That(_tree.IsHovered(_topButton), Is.False);
    }

    [Test]
    public void ReportPointer_AButtonGoingDownOverADisabledButton_PressesNothingAndClicksNothing()
    {
        _top.Enabled = false;

        var clicked = Press(InTheTop);

        Assert.Multiple(() =>
        {
            Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_tree.IsPressed(_topButton), Is.False);
        });
    }

    [Test]
    public void ReportThePointerLeft_WhileAButtonIsPressed_LeavesItNeitherHoveredNorPressed()
    {
        Press(InTheTop);

        _tree.ReportThePointerLeft();

        Assert.Multiple(() =>
        {
            Assert.That(_tree.IsPressed(_topButton), Is.False);
            Assert.That(_tree.IsHovered(_topButton), Is.False);
        });
    }

    [Test]
    public void ReportPointer_AReleaseAfterThePointerLeftAndCameBack_IsNoClick()
    {
        Press(InTheTop);
        _tree.ReportThePointerLeft();

        var clicked = Release(InTheTop);

        Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget), "the press ended when the pointer went away");
    }

    [Test]
    public void ReportPointer_AReleaseOverTheWidgetThatTookTheIndexOfAPressedOne_IsNoClick()
    {
        Press(InTheTop);
        _tree.Clear();
        var rebuilt = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Button),
            Box,
            new ButtonWidget("buy", new FixedAdvanceFontFace(), 2));
        _tree.LayOut(Screen, Screen);

        var clicked = Release(InTheTop);

        Assert.Multiple(() =>
        {
            Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget), "the widget that was pressed is gone");
            Assert.That(_tree.IsPressed(rebuilt), Is.False);
        });
    }

    [Test]
    public void LayOut_AFrameInWhichOnlyTheHoverMoved_LaysOutNoWidgetAgain()
    {
        Move(InTheTop);
        _tree.LayOut(Screen, Screen);

        Move(InTheBottom);
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.WidgetsLaidOutAgain, Is.Zero);
    }

    [Test]
    public void PointerIsTaken_ThePointerOverAWidgetThatAnswersIt_IsTrue()
    {
        Move(InTheTop);

        Assert.That(_tree.PointerIsTaken, Is.True);
    }

    [Test]
    public void PointerIsTaken_ThePointerBesideEveryWidget_IsFalse()
    {
        Move(InTheTop);

        Move(Beside);

        Assert.That(_tree.PointerIsTaken, Is.False);
    }

    [Test]
    public void PointerIsTaken_ThePointerOverADisabledButton_IsFalse()
    {
        _top.Enabled = false;

        Move(InTheTop);

        Assert.That(_tree.PointerIsTaken, Is.False);
    }

    /// <summary>
    /// A press that began on a widget keeps the pointer where the pointer goes: dragged off every widget the
    /// screen still owns it, and the release that ends the press is still the screen's and not the game's.
    /// </summary>
    [Test]
    public void PointerIsTaken_APressDraggedOffEveryWidgetAndReleasedThere_StaysTrueUntilTheFrameAfter()
    {
        Press(InTheTop);
        Assert.That(_tree.PointerIsTaken, Is.True, "the frame the press began in");

        Move(Beside, held: true);
        Assert.That(_tree.PointerIsTaken, Is.True, "dragged off every widget");

        Release(Beside);
        Assert.That(_tree.PointerIsTaken, Is.True, "the frame the press ended in");

        Move(Beside);

        Assert.That(_tree.PointerIsTaken, Is.False);
    }

    [Test]
    public void PointerIsTaken_AfterThePointerLeftTheWindowWhilePressed_IsFalse()
    {
        Press(InTheTop);

        _tree.ReportThePointerLeft();

        Assert.That(_tree.PointerIsTaken, Is.False);
    }

    private int Move((int X, int Y) at, bool held = false) =>
        _tree.ReportPointer(new PointerFrame(at.X, at.Y) { IsDown = held }, WidgetLooks.Neutral);

    private int Press((int X, int Y) at) =>
        _tree.ReportPointer(
            new PointerFrame(at.X, at.Y) { WentDown = true, IsDown = true }, WidgetLooks.Neutral);

    // One frame carrying a press, its release and a second press: the platform collects a frame's button
    // changes, so the same three flags say both "a whole click and another press" and "a release and a
    // press", and the button is still down as the frame ends either way.
    private int ClickAndPressAgain((int X, int Y) at) =>
        _tree.ReportPointer(
            new PointerFrame(at.X, at.Y) { WentDown = true, WentUp = true, IsDown = true }, WidgetLooks.Neutral);

    private int Release((int X, int Y) at) =>
        _tree.ReportPointer(new PointerFrame(at.X, at.Y) { WentUp = true }, WidgetLooks.Neutral);
}
