// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A disabled widget answers nothing and still stands in front of whatever is behind it: the pointer over it
/// and a press begun on it are the screen's, so neither the game nor a widget underneath gets a click the
/// player aimed at a greyed-out control.
/// </summary>
[TestFixture]
internal sealed class DisabledWidgetPointerTests
{
    private const int Screen = 40;
    private const int Half = Screen / 2;

    private static readonly (int X, int Y) OnTheDead = (10, 10);
    private static readonly (int X, int Y) OnTheLive = (10, 30);
    private static readonly (int X, int Y) Beside = (30, 10);

    private static readonly WidgetLayout Box = new() { Width = Half, Height = Half };

    private WidgetTree _tree = null!;
    private ButtonWidget _dead = null!;
    private int _deadButton;
    private int _liveButton;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        var button = _tree.KindFor(WidgetTree.Button);
        _dead = new ButtonWidget("buy", new FixedAdvanceFontFace(), 2) { Enabled = false };
        _deadButton = _tree.Add(WidgetTree.Root, button, Box, _dead);
        _liveButton = _tree.Add(
            WidgetTree.Root, button, Box, new ButtonWidget("sell", new FixedAdvanceFontFace(), 2));
        _tree.LayOut(Screen, Screen);
    }

    private static IEnumerable<TestCaseData> DisabledWidgets()
    {
        var face = new FixedAdvanceFontFace();
        yield return new TestCaseData(WidgetTree.Button, new ButtonWidget("buy", face, 2) { Enabled = false })
            .SetArgDisplayNames("button");
        yield return new TestCaseData(WidgetTree.Checkbox, new CheckboxWidget("buy", face, 2) { Enabled = false })
            .SetArgDisplayNames("checkbox");
        yield return new TestCaseData(WidgetTree.TextField, new TextFieldWidget(face, 2) { Enabled = false })
            .SetArgDisplayNames("text field");
        yield return new TestCaseData(WidgetTree.NumberField, new NumberFieldWidget(face, 2, NumberRange.OfWholeNumbers(0, 9)) { Enabled = false })
            .SetArgDisplayNames("number field");
    }

    [TestCaseSource(nameof(DisabledWidgets))]
    public void ReportPointer_APressOnADisabledWidget_IsTheScreensAndDoesNothing(NamespacedId kind, object state)
    {
        var tree = new WidgetTree();
        var widget = tree.Add(WidgetTree.Root, tree.KindFor(kind), Box, state);
        tree.LayOut(Screen, Screen);

        var clicked = tree.ReportPointer(
            new PointerFrame(OnTheDead.X, OnTheDead.Y) { WentDown = true, IsDown = true });

        Assert.Multiple(() =>
        {
            Assert.That(tree.PointerIsTaken, Is.True);
            Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(tree.IsHovered(widget), Is.False);
            Assert.That(tree.IsPressed(widget), Is.False);
            Assert.That(tree.Focused, Is.EqualTo(WidgetTree.NoWidget));
        });
    }

    [Test]
    public void PointerIsTaken_APressBegunOnADisabledButtonAndDraggedOff_StaysTrueUntilTheFrameAfterItsRelease()
    {
        Report(OnTheDead, wentDown: true, isDown: true);

        Report(Beside, isDown: true);
        Assert.That(_tree.PointerIsTaken, Is.True, "dragged off every widget");

        Report(Beside, wentUp: true);
        Assert.That(_tree.PointerIsTaken, Is.True, "the frame the press ended in");

        Report(Beside);
        Assert.That(_tree.PointerIsTaken, Is.False);
    }

    [Test]
    public void ReportPointer_APressBegunOnADisabledButtonAndReleasedOnALiveOne_ClicksNothing()
    {
        Report(OnTheDead, wentDown: true, isDown: true);

        Report(OnTheLive, isDown: true);
        Assert.That(_tree.IsHovered(_liveButton), Is.False, "the press is spoken for");

        Assert.That(Report(OnTheLive, wentUp: true), Is.EqualTo(WidgetTree.NoWidget));
    }

    [Test]
    public void ReportPointer_AButtonEnabledWhileAPressBegunOnItIsHeld_IsNotClickedByTheRelease()
    {
        Report(OnTheDead, wentDown: true, isDown: true);
        _dead.Enabled = true;

        Assert.That(Report(OnTheDead, wentUp: true), Is.EqualTo(WidgetTree.NoWidget));
    }

    [Test]
    public void ReportPointer_AReleaseAndANewPressOnALiveButtonInOneFrame_PressesItWithoutAClick()
    {
        Report(OnTheDead, wentDown: true, isDown: true);

        var clicked = Report(OnTheLive, wentDown: true, wentUp: true, isDown: true);

        Assert.Multiple(() =>
        {
            Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_tree.IsPressed(_liveButton), Is.True);
        });
    }

    [Test]
    public void PointerIsTaken_ALivePressReleasedAndBegunAgainOnADisabledButtonInOneFrame_IsKeptWhenDraggedOff()
    {
        Report(OnTheLive, wentDown: true, isDown: true);
        Report(OnTheDead, wentDown: true, wentUp: true, isDown: true);

        Report(Beside, isDown: true);

        Assert.That(_tree.PointerIsTaken, Is.True);
    }

    [Test]
    public void PointerIsTaken_AfterThePointerLeftWhileAPressOnADisabledButtonWasHeld_IsFalse()
    {
        Report(OnTheDead, wentDown: true, isDown: true);

        _tree.ReportThePointerLeft();
        Report(Beside);

        Assert.That(_tree.PointerIsTaken, Is.False);
    }

    [Test]
    public void ReportPointer_ADisabledButtonDrawnOverALiveOne_KeepsTheClickFromIt()
    {
        var tree = new WidgetTree();
        var button = tree.KindFor(WidgetTree.Button);

        // A holder one unit high whose button overflows it, so the button after the holder is drawn over it.
        var holder = tree.Add(
            WidgetTree.Root, tree.KindFor(WidgetTree.Column), new WidgetLayout { Width = Half, Height = 1 });
        tree.Add(
            WidgetTree.Root, button, Box, new ButtonWidget("sell", new FixedAdvanceFontFace(), 2) { Enabled = false });
        var behind = tree.Add(holder, button, Box, new ButtonWidget("buy", new FixedAdvanceFontFace(), 2));
        tree.LayOut(Screen, Screen);
        Assert.That(
            tree.PixelRectangleOf(behind).Contains(OnTheDead.X, OnTheDead.Y), Is.True, "the two overlap");

        tree.ReportPointer(new PointerFrame(OnTheDead.X, OnTheDead.Y) { WentDown = true, IsDown = true });

        Assert.Multiple(() =>
        {
            Assert.That(tree.IsPressed(behind), Is.False);
            Assert.That(tree.PointerIsTaken, Is.True);
        });
    }

    [Test]
    public void BlocksPointer_AWidget_AnswersForDisabledButtonsAndNotForContainers()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_tree.BlocksPointer(_deadButton), Is.True);
            Assert.That(_tree.BlocksPointer(_liveButton), Is.True);
            Assert.That(_tree.BlocksPointer(WidgetTree.Root), Is.False);
        });
    }

    private int Report((int X, int Y) at, bool wentDown = false, bool wentUp = false, bool isDown = false) =>
        _tree.ReportPointer(
            new PointerFrame(at.X, at.Y) { WentDown = wentDown, WentUp = wentUp, IsDown = isDown });
}
